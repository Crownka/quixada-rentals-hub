"use client";

import { FormEvent, useState } from "react";
import { ApiError, ingestText, ingestXml } from "@/lib/api";
import { shortenUuid } from "@/lib/formatters";
import type { IngestionBatchResponse } from "@/lib/types";
import { StatusBanner } from "./StatusBanner";

interface IngestionSectionProps {
  onGoToListings: () => void;
  onGoToLogs: (batchId?: string) => void;
}

const SAMPLE_WHATSAPP_TEXT = `Alugo kitnet mobiliada no Planalto Universitário, 1 quarto, pertinho da UFC, R$ 650,00. Chamar no zap: (88) 99988-7766
---
Casa disponível no Centro de Quixadá com 2 quartos e garagem, aluguel 1.100 reais. Tratar: 99876-5432
---
Alugo casa ótima no Combate com 2 quartos, interessados chamar no privado.`;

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
  onGoToListings,
  onGoToLogs,
}: IngestionSectionProps) {
  const [mode, setMode] = useState<"text" | "xml">("text");

  const [textContent, setTextContent] = useState("");
  const [textSourceName, setTextSourceName] = useState("grupo-whatsapp-quixada");

  const [xmlContent, setXmlContent] = useState("");
  const [xmlSourceName, setXmlSourceName] = useState("feed-xml-manual");

  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<IngestionBatchResponse | null>(null);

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
      const response = await ingestText({
        text: textContent,
        sourceName: textSourceName.trim() || undefined,
      });
      setResult(response);
    } catch (err) {
      setError(
        err instanceof ApiError
          ? err.message
          : "Erro inesperado ao enviar mensagens para ingestão."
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
      const response = await ingestXml({
        xml: xmlContent,
        sourceName: xmlSourceName.trim() || undefined,
      });
      setResult(response);
    } catch (err) {
      setError(
        err instanceof ApiError
          ? err.message
          : "Erro inesperado ao enviar XML para ingestão."
      );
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
          Importe mensagens informais de grupos de WhatsApp ou arquivos XML. Duplicatas são ignoradas automaticamente via <code className="rounded bg-slate-100 px-1 py-0.5 text-xs">content_hash</code>.
        </p>
      </div>

      {/* Sub-abas */}
      <div className="inline-flex rounded-xl border border-slate-200 bg-white p-1 shadow-xs">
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
          Texto (WhatsApp)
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

      {/* Formulário Texto */}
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
      ) : (
        /* Formulário XML */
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
      )}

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
                <span className="font-mono text-slate-700" title={result.batchId}>
                  {result.batchId}
                </span>{" "}
                • Origem: <strong>{result.sourceType}</strong>
              </p>
            </div>

            <div className="flex flex-wrap gap-2">
              {result.createdItems > 0 ? (
                <button
                  type="button"
                  onClick={onGoToListings}
                  className="rounded-lg bg-slate-900 px-3.5 py-2 text-xs font-semibold text-white hover:bg-slate-800 cursor-pointer"
                >
                  Ver anúncios
                </button>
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

          <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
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
                Detalhamento por item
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
