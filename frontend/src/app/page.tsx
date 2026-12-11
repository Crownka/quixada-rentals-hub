"use client";

import { useCallback, useEffect, useState } from "react";
import { API_BASE_URL, getHealth } from "@/lib/api";
import type { HealthResponse } from "@/lib/types";
import { IngestionSection } from "@/components/IngestionSection";
import { ListingsSection } from "@/components/ListingsSection";
import { LogsAndJobsSection } from "@/components/LogsAndJobsSection";

type ActiveTab = "listings" | "ingestion" | "logs";

export default function HomePage() {
  const [activeTab, setActiveTab] = useState<ActiveTab>("listings");
  const [selectedBatchId, setSelectedBatchId] = useState<string | undefined>(
    undefined
  );

  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [apiOffline, setApiOffline] = useState(false);

  const checkApiHealth = useCallback(async () => {
    try {
      const response = await getHealth();
      setHealth(response);
      setApiOffline(false);
    } catch {
      setHealth(null);
      setApiOffline(true);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;

    getHealth()
      .then((response) => {
        if (!cancelled) {
          setHealth(response);
          setApiOffline(false);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setHealth(null);
          setApiOffline(true);
        }
      });

    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <div className="min-h-screen flex flex-col">
      {/* Cabeçalho */}
      <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div className="mx-auto flex max-w-6xl flex-col gap-4 px-4 py-4 sm:px-6 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-600 text-sm font-black text-white shadow-xs">
                QR
              </div>
              <div>
                <h1 className="text-lg font-extrabold tracking-tight text-slate-900">
                  Quixadá Rentals Hub
                </h1>
                <p className="text-xs text-slate-500">
                  Central de anúncios de aluguel • Quixadá-CE
                </p>
              </div>
            </div>

            {/* Status da API em mobile */}
            <button
              type="button"
              onClick={() => void checkApiHealth()}
              title={`API: ${API_BASE_URL} (clique para verificar)`}
              className="inline-flex items-center gap-1.5 rounded-full border border-slate-200 bg-slate-50 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100 lg:hidden cursor-pointer"
            >
              <span
                className={`h-2 w-2 rounded-full ${
                  apiOffline
                    ? "bg-rose-500"
                    : health?.status === "healthy"
                      ? "bg-emerald-500"
                      : "bg-amber-400"
                }`}
              />
              {apiOffline
                ? "API offline"
                : health?.status === "healthy"
                  ? "API online"
                  : "Verificando..."}
            </button>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3">
            {/* Navegação */}
            <nav
              aria-label="Navegação principal"
              className="inline-flex rounded-xl border border-slate-200 bg-slate-100 p-1"
            >
              <button
                type="button"
                onClick={() => setActiveTab("listings")}
                className={`rounded-lg px-4 py-2 text-sm font-semibold transition cursor-pointer ${
                  activeTab === "listings"
                    ? "bg-white text-slate-900 shadow-xs"
                    : "text-slate-600 hover:text-slate-900"
                }`}
              >
                Anúncios
              </button>
              <button
                type="button"
                onClick={() => setActiveTab("ingestion")}
                className={`rounded-lg px-4 py-2 text-sm font-semibold transition cursor-pointer ${
                  activeTab === "ingestion"
                    ? "bg-white text-slate-900 shadow-xs"
                    : "text-slate-600 hover:text-slate-900"
                }`}
              >
                Ingestão
              </button>
              <button
                type="button"
                onClick={() => setActiveTab("logs")}
                className={`rounded-lg px-4 py-2 text-sm font-semibold transition cursor-pointer ${
                  activeTab === "logs"
                    ? "bg-white text-slate-900 shadow-xs"
                    : "text-slate-600 hover:text-slate-900"
                }`}
              >
                Logs &amp; Jobs
              </button>
            </nav>

            {/* Status da API em desktop */}
            <button
              type="button"
              onClick={() => void checkApiHealth()}
              title={`API configurada em ${API_BASE_URL} (clique para revalidar)`}
              className="hidden items-center gap-2 rounded-full border border-slate-200 bg-slate-50 px-3 py-1.5 text-xs font-medium text-slate-700 transition hover:bg-slate-100 lg:inline-flex cursor-pointer"
            >
              <span
                className={`h-2 w-2 rounded-full ${
                  apiOffline
                    ? "bg-rose-500"
                    : health?.status === "healthy"
                      ? "bg-emerald-500"
                      : "bg-amber-400"
                }`}
              />
              {apiOffline ? (
                <span className="text-rose-700">API offline</span>
              ) : health?.status === "healthy" ? (
                <span>
                  API online
                  {health.database?.latencyMs !== undefined
                    ? ` • Neon ${health.database.latencyMs}ms`
                    : ""}
                </span>
              ) : health ? (
                <span className="text-amber-700">API com alerta</span>
              ) : (
                <span>Verificando API...</span>
              )}
            </button>
          </div>
        </div>
      </header>

      {/* Conteúdo principal */}
      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 sm:px-6">
        {activeTab === "listings" ? (
          <ListingsSection
            onGoToIngestion={() => setActiveTab("ingestion")}
          />
        ) : null}

        {activeTab === "ingestion" ? (
          <IngestionSection
            onGoToListings={() => setActiveTab("listings")}
            onGoToLogs={(batchId) => {
              setSelectedBatchId(batchId);
              setActiveTab("logs");
            }}
          />
        ) : null}

        {activeTab === "logs" ? (
          <LogsAndJobsSection
            initialBatchId={selectedBatchId}
            onClearBatchFilter={() => setSelectedBatchId(undefined)}
          />
        ) : null}
      </main>

      <footer className="border-t border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl flex-col gap-1 px-4 py-4 text-xs text-slate-500 sm:flex-row sm:items-center sm:justify-between sm:px-6">
          <span>Quixadá Rentals Hub • .NET 10 + PostgreSQL (Neon) + Next.js</span>
          <span className="font-mono">API: {API_BASE_URL}</span>
        </div>
      </footer>
    </div>
  );
}
