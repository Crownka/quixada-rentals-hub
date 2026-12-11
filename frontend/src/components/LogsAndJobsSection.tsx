"use client";

import { useCallback, useEffect, useState } from "react";
import {
  ApiError,
  FEED_XML_URL,
  getJobRuns,
  getLogs,
  triggerExpireListings,
} from "@/lib/api";
import {
  formatDateTimeBr,
  formatJobStatusLabel,
  shortenUuid,
} from "@/lib/formatters";
import type { IngestionLogRecord, JobRunRecord } from "@/lib/types";
import { StatusBanner } from "./StatusBanner";

interface LogsAndJobsSectionProps {
  adminKey: string;
  initialBatchId?: string;
  onClearBatchFilter: () => void;
  onUnauthorized: (reason?: string) => void;
}

function logLevelBadge(level: string): string {
  switch (level.toLowerCase()) {
    case "error":
      return "bg-rose-100 text-rose-800 border-rose-200";
    case "warning":
      return "bg-amber-100 text-amber-800 border-amber-200";
    case "info":
      return "bg-sky-100 text-sky-800 border-sky-200";
    default:
      return "bg-slate-100 text-slate-700 border-slate-200";
  }
}

function jobStatusBadge(status: string): string {
  switch (status.toLowerCase()) {
    case "succeeded":
      return "bg-emerald-100 text-emerald-800 border-emerald-200";
    case "failed":
      return "bg-rose-100 text-rose-800 border-rose-200";
    case "running":
      return "bg-sky-100 text-sky-800 border-sky-200";
    default:
      return "bg-slate-100 text-slate-700 border-slate-200";
  }
}

export function LogsAndJobsSection({
  adminKey,
  initialBatchId,
  onClearBatchFilter,
  onUnauthorized,
}: LogsAndJobsSectionProps) {
  const [levelFilter, setLevelFilter] = useState("");
  const [logsRefreshTick, setLogsRefreshTick] = useState(0);
  const [jobsRefreshTick, setJobsRefreshTick] = useState(0);

  const batchIdFilter = initialBatchId ?? "";

  const [logs, setLogs] = useState<IngestionLogRecord[]>([]);
  const [logsLoading, setLogsLoading] = useState(true);
  const [logsError, setLogsError] = useState<string | null>(null);

  const [jobRuns, setJobRuns] = useState<JobRunRecord[]>([]);
  const [jobsLoading, setJobsLoading] = useState(true);
  const [jobsError, setJobsError] = useState<string | null>(null);

  const [triggeringJob, setTriggeringJob] = useState(false);
  const [lastJobRunFeedback, setLastJobRunFeedback] =
    useState<JobRunRecord | null>(null);

  const reloadLogs = useCallback(() => {
    setLogsLoading(true);
    setLogsError(null);
    setLogsRefreshTick((tick) => tick + 1);
  }, []);

  const reloadJobRuns = useCallback(() => {
    setJobsLoading(true);
    setJobsError(null);
    setJobsRefreshTick((tick) => tick + 1);
  }, []);

  useEffect(() => {
    let cancelled = false;

    getLogs(
      {
        level: levelFilter || undefined,
        batchId: batchIdFilter || undefined,
        limit: 50,
      },
      adminKey
    )
      .then((data) => {
        if (!cancelled) {
          setLogs(data.items ?? []);
          setLogsError(null);
        }
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        if (err instanceof ApiError && err.status === 401) {
          onUnauthorized(err.message);
          return;
        }
        setLogsError(
          err instanceof ApiError
            ? err.message
            : "Erro inesperado ao carregar logs de ingestão."
        );
        setLogs([]);
      })
      .finally(() => {
        if (!cancelled) {
          setLogsLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [adminKey, levelFilter, batchIdFilter, logsRefreshTick, onUnauthorized]);

  useEffect(() => {
    let cancelled = false;

    getJobRuns({ limit: 20 }, adminKey)
      .then((data) => {
        if (!cancelled) {
          setJobRuns(data.items ?? []);
          setJobsError(null);
        }
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        if (err instanceof ApiError && err.status === 401) {
          onUnauthorized(err.message);
          return;
        }
        setJobsError(
          err instanceof ApiError
            ? err.message
            : "Erro inesperado ao carregar histórico de jobs."
        );
        setJobRuns([]);
      })
      .finally(() => {
        if (!cancelled) {
          setJobsLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [adminKey, jobsRefreshTick, onUnauthorized]);

  async function handleRunExpiration() {
    setTriggeringJob(true);
    setJobsError(null);
    setLastJobRunFeedback(null);

    try {
      const run = await triggerExpireListings(adminKey);
      setLastJobRunFeedback(run);
      reloadJobRuns();
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) {
        onUnauthorized(err.message);
        return;
      }
      setJobsError(
        err instanceof ApiError
          ? err.message
          : "Não foi possível disparar a expiração de anúncios."
      );
    } finally {
      setTriggeringJob(false);
    }
  }

  return (
    <section className="space-y-8">
      {/* Integrações / Feed XML */}
      <div className="flex flex-col gap-3 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h2 className="text-base font-bold text-slate-900">
            Exportação &amp; Feed XML
          </h2>
          <p className="text-sm text-slate-600">
            Acesse o feed XML público atualizado apenas com os anúncios ativos.
          </p>
        </div>

        <a
          href={FEED_XML_URL}
          target="_blank"
          rel="noopener noreferrer"
          className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg border border-emerald-600 bg-emerald-50 px-4 py-2 text-sm font-semibold text-emerald-800 transition hover:bg-emerald-100"
        >
          Abrir Feed XML
          <span aria-hidden="true">↗</span>
        </a>
      </div>

      {/* Seção Job de Expiração */}
      <div className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs">
        <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 className="text-lg font-bold text-slate-900">
              Expiração de Anúncios
            </h2>
            <p className="text-sm text-slate-600">
              Marca automaticamente como expirados os anúncios ativos cuja data de validade já venceu.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={reloadJobRuns}
              disabled={jobsLoading}
              className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
            >
              Atualizar histórico
            </button>
            <button
              type="button"
              onClick={() => void handleRunExpiration()}
              disabled={triggeringJob}
              className="rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white shadow-xs transition hover:bg-emerald-700 disabled:opacity-50 cursor-pointer"
            >
              {triggeringJob
                ? "Executando expiração..."
                : "Executar expiração agora"}
            </button>
          </div>
        </div>

        {lastJobRunFeedback ? (
          <StatusBanner
            variant={
              lastJobRunFeedback.status === "failed" ? "error" : "success"
            }
            title={
              lastJobRunFeedback.status === "failed"
                ? "A execução do job falhou"
                : "Rotina executada com sucesso"
            }
            message={
              lastJobRunFeedback.status === "failed"
                ? lastJobRunFeedback.errorMessage ||
                  "Erro ao executar a rotina de expiração."
                : `${lastJobRunFeedback.itemsProcessed} anúncio(s) expirado(s) em ${lastJobRunFeedback.durationMs ?? 0} ms.`
            }
          />
        ) : null}

        {jobsError ? (
          <StatusBanner
            variant="error"
            title="Falha ao consultar jobs"
            message={jobsError}
            actionLabel="Tentar novamente"
            onAction={reloadJobRuns}
          />
        ) : null}

        {jobsLoading ? (
          <div className="space-y-2 py-2">
            <div className="h-9 animate-pulse rounded-lg bg-slate-100" />
            <div className="h-9 animate-pulse rounded-lg bg-slate-100" />
          </div>
        ) : !jobsError && jobRuns.length === 0 ? (
          <p className="rounded-xl border border-dashed border-slate-200 py-6 text-center text-sm text-slate-500">
            Nenhuma execução registrada ainda. Clique em &ldquo;Executar
            expiração agora&rdquo; para testar.
          </p>
        ) : !jobsError ? (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-left text-sm">
              <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-3 py-2.5">Status</th>
                  <th className="px-3 py-2.5">Job</th>
                  <th className="px-3 py-2.5">Itens expirados</th>
                  <th className="px-3 py-2.5">Duração</th>
                  <th className="px-3 py-2.5">Início</th>
                  <th className="px-3 py-2.5">Detalhes / Erro</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {jobRuns.map((run) => (
                  <tr key={run.id} className="hover:bg-slate-50">
                    <td className="whitespace-nowrap px-3 py-2.5">
                      <span
                        className={`inline-flex rounded-full border px-2.5 py-0.5 text-xs font-semibold ${jobStatusBadge(run.status)}`}
                      >
                        {formatJobStatusLabel(run.status)}
                      </span>
                    </td>
                    <td className="whitespace-nowrap px-3 py-2.5 font-mono text-xs text-slate-700">
                      {run.jobName}
                    </td>
                    <td className="whitespace-nowrap px-3 py-2.5 font-semibold text-slate-900">
                      {run.itemsProcessed}
                    </td>
                    <td className="whitespace-nowrap px-3 py-2.5 text-slate-600">
                      {run.durationMs !== null && run.durationMs !== undefined
                        ? `${run.durationMs} ms`
                        : "—"}
                    </td>
                    <td className="whitespace-nowrap px-3 py-2.5 text-slate-600">
                      {formatDateTimeBr(run.startedAt)}
                    </td>
                    <td className="max-w-xs truncate px-3 py-2.5 text-xs text-slate-600">
                      {run.errorMessage ? (
                        <span className="text-rose-700" title={run.errorMessage}>
                          {run.errorMessage}
                        </span>
                      ) : (
                        <span className="text-slate-400">
                          ID: {shortenUuid(run.id)}
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </div>

      {/* Seção Logs de Ingestão */}
      <div className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-xs">
        <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 className="text-lg font-bold text-slate-900">
              Logs Recentes de Ingestão
            </h2>
            <p className="text-sm text-slate-600">
              Acompanhe importações bem-sucedidas, duplicatas, resumos de mensagens ignoradas e motivos de falha.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {(["", "info", "warning", "error"] as const).map((level) => {
              const active = levelFilter === level;
              const label =
                level === ""
                  ? "Todos"
                  : level === "info"
                    ? "Info"
                    : level === "warning"
                      ? "Warning"
                      : "Error";
              return (
                <button
                  key={level || "all"}
                  type="button"
                  onClick={() => {
                    setLogsLoading(true);
                    setLogsError(null);
                    setLevelFilter(level);
                  }}
                  className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition cursor-pointer ${
                    active
                      ? "bg-slate-900 text-white"
                      : "border border-slate-200 bg-slate-50 text-slate-700 hover:bg-slate-100"
                  }`}
                >
                  {label}
                </button>
              );
            })}

            <button
              type="button"
              onClick={reloadLogs}
              disabled={logsLoading}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
            >
              Atualizar
            </button>
          </div>
        </div>

        {batchIdFilter ? (
          <div className="flex items-center justify-between rounded-lg border border-sky-200 bg-sky-50 px-3.5 py-2 text-xs text-sky-900">
            <span>
              Filtrando logs do lote:{" "}
              <code className="font-mono font-semibold">{batchIdFilter}</code>
            </span>
            <button
              type="button"
              onClick={() => {
                setLogsLoading(true);
                setLogsError(null);
                onClearBatchFilter();
              }}
              className="font-semibold underline hover:text-sky-700 cursor-pointer"
            >
              Remover filtro de lote
            </button>
          </div>
        ) : null}

        {logsError ? (
          <StatusBanner
            variant="error"
            title="Falha ao carregar logs"
            message={logsError}
            actionLabel="Tentar novamente"
            onAction={reloadLogs}
          />
        ) : null}

        {logsLoading ? (
          <div className="space-y-2 py-2">
            <div className="h-10 animate-pulse rounded-lg bg-slate-100" />
            <div className="h-10 animate-pulse rounded-lg bg-slate-100" />
            <div className="h-10 animate-pulse rounded-lg bg-slate-100" />
          </div>
        ) : !logsError && logs.length === 0 ? (
          <p className="rounded-xl border border-dashed border-slate-200 py-8 text-center text-sm text-slate-500">
            Nenhum log encontrado para os filtros selecionados.
          </p>
        ) : !logsError ? (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-left text-sm">
              <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-3 py-2.5">Nível</th>
                  <th className="px-3 py-2.5">Data/Hora</th>
                  <th className="px-3 py-2.5">Mensagem</th>
                  <th className="px-3 py-2.5">Trecho original</th>
                  <th className="px-3 py-2.5">Lote</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {logs.map((log) => (
                  <tr key={log.id} className="align-top hover:bg-slate-50">
                    <td className="whitespace-nowrap px-3 py-2.5">
                      <span
                        className={`inline-flex rounded-full border px-2.5 py-0.5 text-xs font-semibold uppercase ${logLevelBadge(log.level)}`}
                      >
                        {log.level}
                      </span>
                    </td>
                    <td className="whitespace-nowrap px-3 py-2.5 text-xs text-slate-600">
                      {formatDateTimeBr(log.createdAt)}
                    </td>
                    <td className="px-3 py-2.5 text-slate-800">
                      {log.message}
                    </td>
                    <td className="max-w-xs px-3 py-2.5 text-xs text-slate-500">
                      {log.rawSnippet ? (
                        <span className="line-clamp-2" title={log.rawSnippet}>
                          {log.rawSnippet}
                        </span>
                      ) : (
                        "—"
                      )}
                    </td>
                    <td className="whitespace-nowrap px-3 py-2.5 font-mono text-xs text-slate-500">
                      <span title={log.batchId}>{shortenUuid(log.batchId)}</span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </div>
    </section>
  );
}
