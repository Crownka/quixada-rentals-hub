"use client";

import Link from "next/link";
import { ChangeEvent, FormEvent, useRef, useState } from "react";
import {
  ApiError,
  ingestText,
  ingestWhatsAppExportFile,
  ingestWhatsAppExportText,
  ingestXml,
  MAX_EXPORT_FILE_BYTES,
} from "@/lib/api";
import { shortenUuid } from "@/lib/formatters";
import type { IngestionBatchResponse } from "@/lib/types";
import { StatusBanner } from "./StatusBanner";

interface IngestionSectionProps {
  adminKey: string;
  onGoToLogs: (batchId?: string) => void;
  onUnauthorized: (reason?: string) => void;
}

type IngestionMode = "export" | "text" | "xml";

const SAMPLE_WHATSAPP_TEXT = `Alugo kitnet mobiliada no Planalto Universitário, 1 quarto, água inclusa, pertinho da UFC, R$ 650,00. Chamar no zap: (88) 99988-7766
---
Alugo casa no Centro de Quixadá com 2 quartos e garagem, valor no privado. Tratar: 99876-5432
---
Procuro kitnet até 500 reais perto da UFC, alguém sabe?`;

const SAMPLE_XML = `<?xml version="1.0" encoding="utf-8"?>
<listings>
  <listing>
    <externalId>quixada-xml-001</externalId>
    <title>Apartamento 2 quartos no Irajá</title>
    <description>Apartamento ventilado próximo ao comércio local.</description>
    <propertyType>apartamento</propertyType>
    <neighborhood>Irajá</neighborhood>
    <priceMonthly>950.00</priceMonthly>
    <bedrooms>2</bedrooms>
    <contactName>Imobiliária Sertão</contactName>
    <contactPhone>(88) 99911-2233</contactPhone>
  </listing>
  <listing>
    <externalId>quixada-xml-002</externalId>
    <title>Kitnet no Planalto Universitário</title>
    <propertyType>kitnet</propertyType>
    <neighborhood>Planalto Universitário</neighborhood>
    <priceMonthly>620.00</priceMonthly>
    <bedrooms>1</bedrooms>
    <contactPhone>88999445566</contactPhone>
  </listing>
</listings>`;

function buildFreshWhatsAppExportSample(): string {
  const now = new Date();
  const day = String(now.getDate()).padStart(2, "0");
  const month = String(now.getMonth() + 1).padStart(2, "0");
  const year = now.getFullYear();
  const today = `${day}/${month}/${year}`;

  return [
    `${today} 09:10 - +55 88 99911-2233: Alugo kitnet no Planalto Universitário perto da UFC`,
    `1 quarto, água inclusa, R$ 680,00`,
    `${today} 09:14 - Maria: Alguém sabe de casa pra alugar no Combate?`,
    `${today} 09:16 - Pedro: Bom dia pessoal!`,
    `${today} 09:20 - +55 88 99876-5432: Alugo casa no Centro com 2 quartos e garagem, valor no privado`,
    `${today} 09:25 - Ana: Alugo apto no Irajá, R$ 850`,
  ].join("\n");
}

function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

function itemStatusBadge(status: string): { label: string; className: string } {
  switch (status.toLowerCase()) {
    case "created":
      return {
        label: "Criado",
        className: "bg-emerald-100 text-emerald-800 border-emerald-200",
      };
    case "duplicate":
      return {
        label: "Duplicado",
        className: "bg-amber-100 text-amber-800 border-amber-200",
      };
    case "failed":
      return {
        label: "Erro",
        className: "bg-rose-100 text-rose-800 border-rose-200",
      };
    default:
      return {
        label: status,
        className: "bg-slate-100 text-slate-700 border-slate-200",
      };
  }
}

export function IngestionSection({
  adminKey,
  onGoToLogs,
  onUnauthorized,
}: IngestionSectionProps) {
  const [mode, setMode] = useState<IngestionMode>("export");

  // Export do WhatsApp (.txt ou texto colado)
  const [exportFile, setExportFile] = useState<File | null>(null);
  const [exportText, setExportText] = useState("");
  const [exportSourceName, setExportSourceName] = useState("");
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  // Texto livre
  const [textContent, setTextContent] = useState("");
  const [textSourceName, setTextSourceName] = useState("grupo-whatsapp-quixada");

  // XML
  const [xmlContent, setXmlContent] = useState("");
  const [xmlSourceName, setXmlSourceName] = useState("feed-xml-manual");

  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<IngestionBatchResponse | null>(null);

  function handleApiFailure(err: unknown, fallbackMessage: string) {
    if (err instanceof ApiError) {
      if (err.status === 401) {
        onUnauthorized(err.message);
        return;
      }
      setError(err.message);
      return;
    }

    setError(fallbackMessage);
  }

  function handleExportFileChange(event: ChangeEvent<HTMLInputElement>) {
    const selected = event.target.files?.[0] ?? null;
    setError(null);

    if (!selected) {
      setExportFile(null);
      return;
    }

    if (selected.size > MAX_EXPORT_FILE_BYTES) {
      setExportFile(null);
      if (fileInputRef.current) {
        fileInputRef.current.value = "";
      }
      setError(
        "O arquivo selecionado excede o limite de 5 MB. Divida a exportação em partes menores."
      );
      return;
    }

    setExportFile(selected);
  }

  function clearExportFile() {
    setExportFile(null);
    if (fileInputRef.current) {
      fileInputRef.current.value = "";
    }
  }

  async function handleExportSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (!exportFile && !exportText.trim()) {
      setError(
        "Selecione um arquivo .txt exportado do WhatsApp ou cole o conteúdo da conversa abaixo."
      );
      return;
    }

    setSubmitting(true);
    setError(null);
    setResult(null);

    try {
      const response = exportFile
        ? await ingestWhatsAppExportFile(
            exportFile,
            exportSourceName.trim() || undefined,
            adminKey
          )
        : await ingestWhatsAppExportText(
            {
              text: exportText,
              sourceName: exportSourceName.trim() || undefined,
            },
            adminKey
          );

      setResult(response);
    } catch (err) {
      handleApiFailure(
        err,
        "Erro inesperado ao importar a exportação do WhatsApp."
      );
    } finally {
      setSubmitting(false);
    }
  }

  async function handleTextSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!textContent.trim()) {
      setError("Cole ao menos uma mensagem de texto antes de enviar.");
      return;
    }

    setSubmitting(true);
    setError(null);
    setResult(null);

    try {
      const response = await ingestText(
        {
          text: textContent,
          sourceName: textSourceName.trim() || undefined,
        },
        adminKey
      );
      setResult(response);
    } catch (err) {
      handleApiFailure(
        err,
        "Erro inesperado ao enviar mensagens para ingestão."
      );
    } finally {
      setSubmitting(false);
    }
  }

  async function handleXmlSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!xmlContent.trim()) {
      setError("Cole o conteúdo XML antes de enviar.");
      return;
    }

    setSubmitting(true);
    setError(null);
    setResult(null);

    try {
      const response = await ingestXml(
        {
          xml: xmlContent,
          sourceName: xmlSourceName.trim() || undefined,
        },
        adminKey
      );
      setResult(response);
    } catch (err) {
      handleApiFailure(err, "Erro inesperado ao enviar XML para ingestão.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <section className="space-y-6">
      <div>
        <h2 className="text-xl font-bold text-slate-900">
          Ingestão de Anúncios
        </h2>
        <p className="text-sm text-slate-600">
          Importe conversas exportadas do WhatsApp (.txt), textos soltos ou documentos XML. Procura de imóveis, conversas casuais e duplicatas são filtrados automaticamente.
        </p>
      </div>

      {/* Sub-abas */}
      <div className="inline-flex flex-wrap rounded-xl border border-slate-200 bg-white p-1 shadow-xs">
        <button
          type="button"
          onClick={() => {
            setMode("export");
            setError(null);
          }}
          className={`rounded-lg px-4 py-2 text-sm font-semibold transition cursor-pointer ${
            mode === "export"
              ? "bg-slate-900 text-white"
              : "text-slate-600 hover:text-slate-900"
          }`}
        >
          Export do WhatsApp (.txt)
        </button>
        <button
          type="button"
          onClick={() => {
            setMode("text");
            setError(null);
          }}
          className={`rounded-lg px-4 py-2 text-sm font-semibold transition cursor-pointer ${
            mode === "text"
              ? "bg-slate-900 text-white"
              : "text-slate-600 hover:text-slate-900"
          }`}
        >
          Texto livre
        </button>
        <button
          type="button"
          onClick={() => {
            setMode("xml");
            setError(null);
          }}
          className={`rounded-lg px-4 py-2 text-sm font-semibold transition cursor-pointer ${
            mode === "xml"
              ? "bg-slate-900 text-white"
              : "text-slate-600 hover:text-slate-900"
          }`}
        >
          XML
        </button>
      </div>

      {/* Formulário Export do WhatsApp */}
      {mode === "export" ? (
        <form
          onSubmit={handleExportSubmit}
          className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs"
        >
          <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
            <div className="flex-1 space-y-1">
              <label
                htmlFor="export-source-name"
                className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
              >
                Nome do grupo ou origem (opcional)
              </label>
              <input
                id="export-source-name"
                type="text"
                value={exportSourceName}
                onChange={(e) => setExportSourceName(e.target.value)}
                placeholder="Ex.: grupo-alugueis-quixada"
                className="w-full max-w-md rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
              />
            </div>

            <button
              type="button"
              onClick={() => {
                clearExportFile();
                setExportText(buildFreshWhatsAppExportSample());
                setError(null);
              }}
              className="rounded-lg border border-emerald-200 bg-emerald-50 px-3.5 py-2 text-xs font-semibold text-emerald-800 transition hover:bg-emerald-100 cursor-pointer"
            >
              Preencher exemplo de export
            </button>
          </div>

          {/* Upload de arquivo .txt */}
          <div className="space-y-2 rounded-xl border border-dashed border-slate-300 bg-slate-50/70 p-4">
            <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <div className="space-y-0.5">
                <label
                  htmlFor="whatsapp-export-file"
                  className="block text-sm font-semibold text-slate-800"
                >
                  Enviar arquivo .txt exportado do WhatsApp
                </label>
                <p className="text-xs text-slate-500">
                  Aceita exportação padrão Android/iOS (limite de 5 MB). Mensagens com mais de 30 dias são ignoradas automaticamente.
                </p>
              </div>
              <input
                ref={fileInputRef}
                id="whatsapp-export-file"
                type="file"
                accept=".txt,text/plain"
                onChange={handleExportFileChange}
                className="block text-xs text-slate-600 file:mr-3 file:rounded-lg file:border-0 file:bg-slate-900 file:px-3.5 file:py-2 file:text-xs file:font-semibold file:text-white hover:file:bg-slate-800 file:cursor-pointer"
              />
            </div>

            {exportFile ? (
              <div className="flex items-center justify-between rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs text-emerald-900">
                <span>
                  Arquivo selecionado: <strong>{exportFile.name}</strong> (
                  {formatFileSize(exportFile.size)})
                </span>
                <button
                  type="button"
                  onClick={clearExportFile}
                  className="font-semibold text-emerald-800 underline hover:text-emerald-950 cursor-pointer"
                >
                  Remover arquivo
                </button>
              </div>
            ) : null}
          </div>

          {/* Ou colar conteúdo exportado */}
          <div className="space-y-1">
            <label
              htmlFor="whatsapp-export-text"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
            >
              Ou cole o conteúdo do .txt (formato{" "}
              <code className="rounded bg-slate-100 px-1">
                dd/mm/aaaa HH:mm - Remetente: mensagem
              </code>
              )
            </label>
            <textarea
              id="whatsapp-export-text"
              rows={8}
              value={exportText}
              disabled={Boolean(exportFile)}
              onChange={(e) => setExportText(e.target.value)}
              placeholder={
                exportFile
                  ? "Remova o arquivo acima para colar o texto manualmente."
                  : "11/12/2026 09:10 - +55 88 99911-2233: Alugo kitnet no Planalto Universitário, R$ 650..."
              }
              className="w-full rounded-xl border border-slate-300 p-3 font-mono text-xs leading-relaxed text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200 disabled:bg-slate-100 disabled:text-slate-500"
            />
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3">
            <button
              type="button"
              onClick={() => {
                clearExportFile();
                setExportText("");
                setResult(null);
                setError(null);
              }}
              className="text-sm font-medium text-slate-500 hover:text-slate-800 cursor-pointer"
            >
              Limpar tudo
            </button>

            <button
              type="submit"
              disabled={submitting}
              className="rounded-xl bg-emerald-600 px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-emerald-700 disabled:opacity-50 cursor-pointer"
            >
              {submitting
                ? "Processando exportação..."
                : exportFile
                  ? "Importar arquivo .txt"
                  : "Importar conversa"}
            </button>
          </div>
        </form>
      ) : null}

      {/* Formulário Texto livre */}
      {mode === "text" ? (
        <form
          onSubmit={handleTextSubmit}
          className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs"
        >
          <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
            <div className="flex-1 space-y-1">
              <label
                htmlFor="text-source-name"
                className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
              >
                Identificação da origem (opcional)
              </label>
              <input
                id="text-source-name"
                type="text"
                value={textSourceName}
                onChange={(e) => setTextSourceName(e.target.value)}
                placeholder="Ex.: grupo-alugueis-ufc"
                className="w-full max-w-md rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
              />
            </div>

            <button
              type="button"
              onClick={() => {
                setTextContent(SAMPLE_WHATSAPP_TEXT);
                setError(null);
              }}
              className="rounded-lg border border-emerald-200 bg-emerald-50 px-3.5 py-2 text-xs font-semibold text-emerald-800 transition hover:bg-emerald-100 cursor-pointer"
            >
              Preencher exemplo de Quixadá
            </button>
          </div>

          <div className="space-y-1">
            <label
              htmlFor="whatsapp-messages"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
            >
              Mensagens de texto (separe várias mensagens usando{" "}
              <code className="rounded bg-slate-100 px-1">---</code> em uma linha)
            </label>
            <textarea
              id="whatsapp-messages"
              rows={8}
              value={textContent}
              onChange={(e) => setTextContent(e.target.value)}
              placeholder="Cole aqui uma ou mais mensagens de grupos de WhatsApp de Quixadá..."
              className="w-full rounded-xl border border-slate-300 p-3 text-sm leading-relaxed text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
            />
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3">
            <button
              type="button"
              onClick={() => {
                setTextContent("");
                setResult(null);
                setError(null);
              }}
              className="text-sm font-medium text-slate-500 hover:text-slate-800 cursor-pointer"
            >
              Limpar campo
            </button>

            <button
              type="submit"
              disabled={submitting}
              className="rounded-xl bg-emerald-600 px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-emerald-700 disabled:opacity-50 cursor-pointer"
            >
              {submitting ? "Processando mensagens..." : "Importar mensagens"}
            </button>
          </div>
        </form>
      ) : null}

      {/* Formulário XML */}
      {mode === "xml" ? (
        <form
          onSubmit={handleXmlSubmit}
          className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs"
        >
          <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
            <div className="flex-1 space-y-1">
              <label
                htmlFor="xml-source-name"
                className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
              >
                Identificação da origem (opcional)
              </label>
              <input
                id="xml-source-name"
                type="text"
                value={xmlSourceName}
                onChange={(e) => setXmlSourceName(e.target.value)}
                placeholder="Ex.: imobiliaria-quixada.xml"
                className="w-full max-w-md rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
              />
            </div>

            <button
              type="button"
              onClick={() => {
                setXmlContent(SAMPLE_XML);
                setError(null);
              }}
              className="rounded-lg border border-emerald-200 bg-emerald-50 px-3.5 py-2 text-xs font-semibold text-emerald-800 transition hover:bg-emerald-100 cursor-pointer"
            >
              Preencher exemplo XML
            </button>
          </div>

          <div className="space-y-1">
            <label
              htmlFor="xml-payload"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
            >
              Documento XML (&lt;listings&gt;&lt;listing&gt;...&lt;/listing&gt;&lt;/listings&gt;)
            </label>
            <textarea
              id="xml-payload"
              rows={11}
              value={xmlContent}
              onChange={(e) => setXmlContent(e.target.value)}
              placeholder="<listings>...</listings>"
              className="w-full rounded-xl border border-slate-300 p-3 font-mono text-xs leading-relaxed text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
            />
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3">
            <button
              type="button"
              onClick={() => {
                setXmlContent("");
                setResult(null);
                setError(null);
              }}
              className="text-sm font-medium text-slate-500 hover:text-slate-800 cursor-pointer"
            >
              Limpar campo
            </button>

            <button
              type="submit"
              disabled={submitting}
              className="rounded-xl bg-emerald-600 px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-emerald-700 disabled:opacity-50 cursor-pointer"
            >
              {submitting ? "Importando XML..." : "Importar XML"}
            </button>
          </div>
        </form>
      ) : null}

      {error ? (
        <StatusBanner
          variant="error"
          title="Não foi possível concluir a ingestão"
          message={error}
        />
      ) : null}

      {/* Resumo do lote */}
      {result ? (
        <div className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs">
          <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
            <div>
              <div className="flex items-center gap-2">
                <h3 className="text-base font-bold text-slate-900">
                  Resumo do Lote
                </h3>
                <span
                  className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${
                    result.status === "failed"
                      ? "bg-rose-100 text-rose-800"
                      : "bg-emerald-100 text-emerald-800"
                  }`}
                >
                  {result.status === "failed" ? "Falhou" : "Concluído"}
                </span>
              </div>
              <p className="mt-0.5 text-xs text-slate-500">
                Lote:{" "}
                <span
                  className="font-mono text-slate-700"
                  title={result.batchId}
                >
                  {result.batchId}
                </span>{" "}
                • Origem: <strong>{result.sourceType}</strong>
              </p>
            </div>

            <div className="flex flex-wrap gap-2">
              {result.createdItems > 0 ? (
                <Link
                  href="/"
                  className="rounded-lg bg-slate-900 px-3.5 py-2 text-xs font-semibold text-white hover:bg-slate-800"
                >
                  Ver no portal público
                </Link>
              ) : null}
              <button
                type="button"
                onClick={() => onGoToLogs(result.batchId)}
                className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Ver logs deste lote
              </button>
            </div>
          </div>

          {result.errorSummary ? (
            <StatusBanner
              variant={result.status === "failed" ? "error" : "warning"}
              message={result.errorSummary}
            />
          ) : null}

          <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-3">
              <p className="text-xs font-medium text-slate-500">Total</p>
              <p className="mt-1 text-2xl font-bold text-slate-900">
                {result.totalItems}
              </p>
            </div>
            <div className="rounded-xl border border-emerald-200 bg-emerald-50 p-3">
              <p className="text-xs font-medium text-emerald-700">Criados</p>
              <p className="mt-1 text-2xl font-bold text-emerald-800">
                {result.createdItems}
              </p>
            </div>
            <div className="rounded-xl border border-amber-200 bg-amber-50 p-3">
              <p className="text-xs font-medium text-amber-700">Duplicados</p>
              <p className="mt-1 text-2xl font-bold text-amber-800">
                {result.duplicateItems}
              </p>
            </div>
            <div className="rounded-xl border border-sky-200 bg-sky-50 p-3">
              <p className="text-xs font-medium text-sky-700">Ignorados</p>
              <p className="mt-1 text-2xl font-bold text-sky-800">
                {result.ignoredItems ?? 0}
              </p>
            </div>
            <div className="rounded-xl border border-rose-200 bg-rose-50 p-3">
              <p className="text-xs font-medium text-rose-700">Erros</p>
              <p className="mt-1 text-2xl font-bold text-rose-800">
                {result.failedItems}
              </p>
            </div>
          </div>

          {result.items && result.items.length > 0 ? (
            <div className="space-y-2">
              <h4 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                Detalhamento por item processado
              </h4>
              <ul className="divide-y divide-slate-100 rounded-xl border border-slate-200">
                {result.items.map((item) => {
                  const badge = itemStatusBadge(item.status);
                  return (
                    <li
                      key={`${item.index}-${item.contentHash ?? "nohash"}`}
                      className="flex flex-col gap-1.5 px-4 py-3 text-sm sm:flex-row sm:items-center sm:justify-between"
                    >
                      <div className="flex items-start gap-2.5">
                        <span className="mt-0.5 text-xs font-mono text-slate-400">
                          #{item.index + 1}
                        </span>
                        <span
                          className={`shrink-0 rounded-full border px-2 py-0.5 text-xs font-semibold ${badge.className}`}
                        >
                          {badge.label}
                        </span>
                        <span className="text-slate-700">{item.message}</span>
                      </div>
                      {item.listingId ? (
                        <span
                          className="shrink-0 font-mono text-xs text-slate-400"
                          title={item.listingId}
                        >
                          ID: {shortenUuid(item.listingId)}
                        </span>
                      ) : null}
                    </li>
                  );
                })}
              </ul>
            </div>
          ) : null}
        </div>
      ) : null}
    </section>
  );
}
