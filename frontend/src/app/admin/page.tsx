"use client";

import Link from "next/link";
import { FormEvent, useCallback, useEffect, useState } from "react";
import {
  clearStoredAdminKey,
  readStoredAdminKey,
  saveStoredAdminKey,
} from "@/lib/adminSession";
import { ApiError, getHealth, validateAdminKey } from "@/lib/api";
import type { HealthResponse } from "@/lib/types";
import { IngestionSection } from "@/components/IngestionSection";
import { LogsAndJobsSection } from "@/components/LogsAndJobsSection";
import { StatusBanner } from "@/components/StatusBanner";

type AdminTab = "ingestion" | "logs";
type AuthStatus = "checking" | "locked" | "authenticated";

export default function AdminPage() {
  const [authStatus, setAuthStatus] = useState<AuthStatus>("checking");
  const [adminKey, setAdminKey] = useState<string | null>(null);
  const [keyInput, setKeyInput] = useState("");
  const [showKey, setShowKey] = useState(false);
  const [validating, setValidating] = useState(false);
  const [authError, setAuthError] = useState<{
    title: string;
    message: string;
  } | null>(null);

  const [activeTab, setActiveTab] = useState<AdminTab>("ingestion");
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

  const handleUnauthorized = useCallback((reason?: string) => {
    clearStoredAdminKey();
    setAdminKey(null);
    setAuthStatus("locked");
    setAuthError({
      title: "Autenticação necessária",
      message:
        reason ||
        "A chave administrativa foi recusada pelo servidor. Informe novamente para continuar.",
    });
  }, []);

  useEffect(() => {
    let cancelled = false;

    const storedKey = readStoredAdminKey();
    if (!storedKey) {
      Promise.resolve().then(() => {
        if (!cancelled) {
          setAuthStatus("locked");
        }
      });
      return () => {
        cancelled = true;
      };
    }

    validateAdminKey(storedKey)
      .then(() => {
        if (!cancelled) {
          setAdminKey(storedKey);
          setAuthStatus("authenticated");
          setAuthError(null);
        }
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        if (err instanceof ApiError && err.status === 401) {
          clearStoredAdminKey();
          setAuthError({
            title: "Sessão expirada ou chave inválida",
            message: err.message,
          });
        } else if (err instanceof ApiError && err.status === 503) {
          setAuthError({
            title: "Serviço temporariamente indisponível",
            message: err.message,
          });
        } else if (err instanceof ApiError) {
          setAuthError({
            title: "Não foi possível validar o acesso",
            message: err.message,
          });
        } else {
          setAuthError({
            title: "Erro inesperado",
            message: "Não foi possível validar a sessão administrativa.",
          });
        }

        setAdminKey(null);
        setAuthStatus("locked");
      });

    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (authStatus !== "authenticated") {
      return;
    }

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
  }, [authStatus]);

  async function handleUnlock(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    const trimmed = keyInput.trim();
    if (!trimmed) {
      setAuthError({
        title: "Chave obrigatória",
        message: "Informe sua chave administrativa para continuar.",
      });
      return;
    }

    setValidating(true);
    setAuthError(null);

    try {
      await validateAdminKey(trimmed);
      saveStoredAdminKey(trimmed);
      setAdminKey(trimmed);
      setKeyInput("");
      setShowKey(false);
      setAuthStatus("authenticated");
    } catch (err) {
      if (err instanceof ApiError) {
        const title =
          err.status === 401
            ? "Acesso negado"
            : err.status === 503
              ? "Serviço temporariamente indisponível"
              : "Falha de conexão";
        setAuthError({ title, message: err.message });
      } else {
        setAuthError({
          title: "Erro inesperado",
          message: "Não foi possível validar a chave administrativa.",
        });
      }
    } finally {
      setValidating(false);
    }
  }

  function handleLogout() {
    clearStoredAdminKey();
    setAdminKey(null);
    setSelectedBatchId(undefined);
    setAuthError(null);
    setAuthStatus("locked");
  }

  // Tela de verificação inicial / desbloqueio
  if (authStatus !== "authenticated" || !adminKey) {
    return (
      <div className="min-h-screen flex flex-col">
        <header className="border-b border-slate-200 bg-white">
          <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
            <Link href="/" className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-600 text-sm font-black text-white shadow-xs">
                QR
              </div>
              <div>
                <h1 className="text-lg font-extrabold tracking-tight text-slate-900">
                  Quixadá Rentals Hub
                </h1>
                <p className="text-xs text-slate-500">Área administrativa</p>
              </div>
            </Link>

            <Link
              href="/"
              className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
            >
              ← Voltar ao portal público
            </Link>
          </div>
        </header>

        <main className="mx-auto flex w-full max-w-md flex-1 flex-col justify-center px-4 py-12">
          <div className="space-y-6 rounded-2xl border border-slate-200 bg-white p-6 shadow-xs sm:p-8">
            <div className="space-y-1.5">
              <h2 className="text-xl font-bold text-slate-900">
                Acesso Administrativo
              </h2>
              <p className="text-sm text-slate-600">
                Informe sua chave administrativa para continuar.
              </p>
            </div>

            {authStatus === "checking" ? (
              <div className="space-y-3 py-4">
                <div className="h-10 animate-pulse rounded-lg bg-slate-100" />
                <p className="text-center text-xs text-slate-500">
                  Verificando sessão administrativa...
                </p>
              </div>
            ) : (
              <form onSubmit={handleUnlock} className="space-y-4">
                {authError ? (
                  <StatusBanner
                    variant="error"
                    title={authError.title}
                    message={authError.message}
                  />
                ) : null}

                <div className="space-y-1.5">
                  <label
                    htmlFor="admin-key-input"
                    className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
                  >
                    Chave administrativa
                  </label>
                  <div className="flex gap-2">
                    <input
                      id="admin-key-input"
                      type={showKey ? "text" : "password"}
                      autoComplete="off"
                      value={keyInput}
                      onChange={(e) => setKeyInput(e.target.value)}
                      placeholder="Cole sua chave administrativa..."
                      className="flex-1 rounded-xl border border-slate-300 px-3.5 py-2.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
                    />
                    <button
                      type="button"
                      onClick={() => setShowKey((prev) => !prev)}
                      className="rounded-xl border border-slate-300 bg-white px-3 text-xs font-semibold text-slate-600 hover:bg-slate-50 cursor-pointer"
                    >
                      {showKey ? "Ocultar" : "Mostrar"}
                    </button>
                  </div>
                </div>

                <button
                  type="submit"
                  disabled={validating}
                  className="w-full rounded-xl bg-slate-900 px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-slate-800 disabled:opacity-50 cursor-pointer"
                >
                  {validating ? "Validando chave..." : "Entrar no painel"}
                </button>
              </form>
            )}
          </div>
        </main>

        <footer className="border-t border-slate-200 bg-white">
          <div className="mx-auto flex max-w-6xl items-center justify-center px-4 py-4 text-xs text-slate-500 sm:justify-start sm:px-6">
            <span>Quixadá Rentals Hub • Painel Administrativo</span>
          </div>
        </footer>
      </div>
    );
  }

  // Painel Administrativo autenticado
  return (
    <div className="min-h-screen flex flex-col">
      <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div className="mx-auto flex max-w-6xl flex-col gap-4 px-4 py-4 sm:px-6 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-slate-900 text-sm font-black text-white shadow-xs">
                QR
              </div>
              <div>
                <div className="flex items-center gap-2">
                  <h1 className="text-lg font-extrabold tracking-tight text-slate-900">
                    Painel Administrativo
                  </h1>
                  <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-[11px] font-semibold text-emerald-800">
                    Autenticado
                  </span>
                </div>
                <p className="text-xs text-slate-500">
                  Quixadá Rentals Hub • Ingestão, logs e rotinas
                </p>
              </div>
            </div>

            <button
              type="button"
              onClick={handleLogout}
              className="rounded-lg border border-rose-200 bg-rose-50 px-3 py-1.5 text-xs font-semibold text-rose-700 hover:bg-rose-100 lg:hidden cursor-pointer"
            >
              Sair
            </button>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3">
            <nav
              aria-label="Navegação administrativa"
              className="inline-flex rounded-xl border border-slate-200 bg-slate-100 p-1"
            >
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

            <div className="flex flex-wrap items-center gap-2">
              <button
                type="button"
                onClick={() => void checkApiHealth()}
                title="Clique para verificar a conexão com o servidor"
                className="inline-flex items-center gap-2 rounded-full border border-slate-200 bg-slate-50 px-3 py-1.5 text-xs font-medium text-slate-700 transition hover:bg-slate-100 cursor-pointer"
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

              <Link
                href="/"
                className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
              >
                Portal público
              </Link>

              <button
                type="button"
                onClick={handleLogout}
                className="hidden rounded-lg border border-rose-200 bg-rose-50 px-3 py-1.5 text-xs font-semibold text-rose-700 transition hover:bg-rose-100 lg:inline-flex cursor-pointer"
              >
                Sair
              </button>
            </div>
          </div>
        </div>
      </header>

      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 sm:px-6">
        {activeTab === "ingestion" ? (
          <IngestionSection
            adminKey={adminKey}
            onGoToLogs={(batchId) => {
              setSelectedBatchId(batchId);
              setActiveTab("logs");
            }}
            onUnauthorized={handleUnauthorized}
          />
        ) : null}

        {activeTab === "logs" ? (
          <LogsAndJobsSection
            adminKey={adminKey}
            initialBatchId={selectedBatchId}
            onClearBatchFilter={() => setSelectedBatchId(undefined)}
            onUnauthorized={handleUnauthorized}
          />
        ) : null}
      </main>

      <footer className="border-t border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center justify-center px-4 py-4 text-xs text-slate-500 sm:justify-start sm:px-6">
          <span>Quixadá Rentals Hub • Painel Administrativo</span>
        </div>
      </footer>
    </div>
  );
}
