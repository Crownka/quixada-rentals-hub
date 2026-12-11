"use client";

import { FormEvent, useCallback, useEffect, useState } from "react";
import { ApiError, FEED_XML_URL, getListings } from "@/lib/api";
import {
  buildWhatsAppUrl,
  formatCurrencyBrl,
  formatDateBr,
  formatListingStatusLabel,
  formatPhoneDisplay,
  formatPropertyTypeLabel,
} from "@/lib/formatters";
import type { ListingRecord } from "@/lib/types";
import { StatusBanner } from "./StatusBanner";

interface ListingsSectionProps {
  onGoToIngestion: () => void;
}

const QUICK_NEIGHBORHOODS = [
  "Centro",
  "Planalto Universitário",
  "Combate",
  "Irajá",
  "Campo Novo",
];

function statusBadgeStyle(status: string): string {
  switch (status.toLowerCase()) {
    case "active":
      return "bg-emerald-100 text-emerald-800 border-emerald-200";
    case "expired":
      return "bg-rose-100 text-rose-800 border-rose-200";
    case "inactive":
      return "bg-slate-200 text-slate-700 border-slate-300";
    case "archived":
      return "bg-zinc-200 text-zinc-700 border-zinc-300";
    default:
      return "bg-slate-100 text-slate-700 border-slate-200";
  }
}

export function ListingsSection({ onGoToIngestion }: ListingsSectionProps) {
  const [neighborhood, setNeighborhood] = useState("");
  const [maxPrice, setMaxPrice] = useState("");
  const [status, setStatus] = useState("active");
  const [appliedFilters, setAppliedFilters] = useState({
    neighborhood: "",
    maxPrice: "",
    status: "active",
    refreshTick: 0,
  });

  const [listings, setListings] = useState<ListingRecord[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const triggerReload = useCallback(
    (next: { neighborhood: string; maxPrice: string; status: string }) => {
      setLoading(true);
      setError(null);
      setAppliedFilters((prev) => ({
        ...next,
        refreshTick: prev.refreshTick + 1,
      }));
    },
    []
  );

  useEffect(() => {
    let cancelled = false;

    const parsedMaxPrice = appliedFilters.maxPrice.trim()
      ? Number(appliedFilters.maxPrice.replace(",", "."))
      : undefined;

    getListings({
      neighborhood: appliedFilters.neighborhood.trim() || undefined,
      maxPrice:
        parsedMaxPrice !== undefined && !Number.isNaN(parsedMaxPrice)
          ? parsedMaxPrice
          : undefined,
      status: appliedFilters.status || undefined,
    })
      .then((data) => {
        if (!cancelled) {
          setListings(data.items ?? []);
          setTotal(data.total ?? 0);
          setError(null);
        }
      })
      .catch((err: unknown) => {
        if (!cancelled) {
          const message =
            err instanceof ApiError
              ? err.message
              : "Ocorreu um erro inesperado ao buscar os anúncios.";
          setError(message);
          setListings([]);
          setTotal(0);
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [appliedFilters]);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    triggerReload({ neighborhood, maxPrice, status });
  }

  function handleReset() {
    setNeighborhood("");
    setMaxPrice("");
    setStatus("");
    triggerReload({ neighborhood: "", maxPrice: "", status: "" });
  }

  function handleQuickNeighborhood(selected: string) {
    const nextValue = neighborhood === selected ? "" : selected;
    setNeighborhood(nextValue);
    triggerReload({ neighborhood: nextValue, maxPrice, status });
  }

  return (
    <section className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h2 className="text-xl font-bold text-slate-900">
            Anúncios de Aluguel em Quixadá-CE
          </h2>
          <p className="text-sm text-slate-600">
            Filtre por bairro, faixa de preço ou status e entre em contato direto pelo WhatsApp.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => triggerReload({ neighborhood, maxPrice, status })}
            disabled={loading}
            className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 shadow-xs transition hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
          >
            {loading ? "Atualizando..." : "Atualizar"}
          </button>
          <a
            href={FEED_XML_URL}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-1.5 rounded-lg border border-emerald-600 bg-emerald-50 px-3.5 py-2 text-sm font-semibold text-emerald-800 transition hover:bg-emerald-100"
          >
            Abrir Feed XML
            <span aria-hidden="true">↗</span>
          </a>
        </div>
      </div>

      {/* Filtros */}
      <form
        onSubmit={handleSubmit}
        className="rounded-2xl border border-slate-200 bg-white p-4 shadow-xs space-y-4"
      >
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <div className="space-y-1">
            <label
              htmlFor="filter-neighborhood"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
            >
              Bairro
            </label>
            <input
              id="filter-neighborhood"
              type="text"
              value={neighborhood}
              onChange={(e) => setNeighborhood(e.target.value)}
              placeholder="Ex.: Planalto Universitário"
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
            />
          </div>

          <div className="space-y-1">
            <label
              htmlFor="filter-max-price"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
            >
              Preço máximo (R$)
            </label>
            <input
              id="filter-max-price"
              type="number"
              min="0"
              step="50"
              value={maxPrice}
              onChange={(e) => setMaxPrice(e.target.value)}
              placeholder="Ex.: 900"
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
            />
          </div>

          <div className="space-y-1">
            <label
              htmlFor="filter-status"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
            >
              Status
            </label>
            <select
              id="filter-status"
              value={status}
              onChange={(e) => {
                const nextStatus = e.target.value;
                setStatus(nextStatus);
                triggerReload({ neighborhood, maxPrice, status: nextStatus });
              }}
              className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 focus:border-emerald-500 focus:outline-none focus:ring-2 focus:ring-emerald-200"
            >
              <option value="">Todos os status</option>
              <option value="active">Ativos</option>
              <option value="expired">Expirados</option>
              <option value="inactive">Inativos</option>
              <option value="archived">Arquivados</option>
            </select>
          </div>

          <div className="flex items-end gap-2">
            <button
              type="submit"
              disabled={loading}
              className="flex-1 rounded-lg bg-slate-900 px-4 py-2 text-sm font-semibold text-white transition hover:bg-slate-800 disabled:opacity-50 cursor-pointer"
            >
              Filtrar
            </button>
            <button
              type="button"
              onClick={handleReset}
              disabled={loading}
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
            >
              Limpar
            </button>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2 pt-1">
          <span className="text-xs font-medium text-slate-500">
            Bairros rápidos:
          </span>
          {QUICK_NEIGHBORHOODS.map((item) => {
            const selected =
              neighborhood.toLowerCase() === item.toLowerCase();
            return (
              <button
                key={item}
                type="button"
                onClick={() => handleQuickNeighborhood(item)}
                className={`rounded-full px-3 py-1 text-xs font-medium transition cursor-pointer ${
                  selected
                    ? "bg-emerald-600 text-white"
                    : "bg-slate-100 text-slate-700 hover:bg-slate-200"
                }`}
              >
                {item}
              </button>
            );
          })}
        </div>
      </form>

      {error ? (
        <StatusBanner
          variant="error"
          title="Falha ao carregar anúncios"
          message={error}
          actionLabel="Tentar novamente"
          onAction={() => triggerReload({ neighborhood, maxPrice, status })}
        />
      ) : null}

      {/* Contagem */}
      {!error && !loading ? (
        <div className="flex items-center justify-between text-sm text-slate-600">
          <span>
            <strong className="font-semibold text-slate-900">{total}</strong>{" "}
            {total === 1 ? "anúncio encontrado" : "anúncios encontrados"}
          </span>
        </div>
      ) : null}

      {/* Loading skeleton */}
      {loading ? (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {Array.from({ length: 6 }).map((_, idx) => (
            <div
              key={idx}
              className="h-56 animate-pulse rounded-2xl border border-slate-200 bg-white p-5"
            >
              <div className="h-4 w-24 rounded bg-slate-200" />
              <div className="mt-3 h-6 w-3/4 rounded bg-slate-200" />
              <div className="mt-4 h-7 w-1/3 rounded bg-slate-200" />
              <div className="mt-4 space-y-2">
                <div className="h-3 w-full rounded bg-slate-100" />
                <div className="h-3 w-5/6 rounded bg-slate-100" />
              </div>
            </div>
          ))}
        </div>
      ) : null}

      {/* Lista vazia */}
      {!loading && !error && listings.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-10 text-center">
          <h3 className="text-base font-semibold text-slate-900">
            Nenhum anúncio encontrado
          </h3>
          <p className="mt-1 text-sm text-slate-600">
            Ajuste os filtros aplicados ou importe novos anúncios de WhatsApp/XML na aba de Ingestão.
          </p>
          <div className="mt-5 flex flex-wrap justify-center gap-3">
            <button
              type="button"
              onClick={handleReset}
              className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Mostrar todos os anúncios
            </button>
            <button
              type="button"
              onClick={onGoToIngestion}
              className="rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-700 cursor-pointer"
            >
              Ir para Ingestão
            </button>
          </div>
        </div>
      ) : null}

      {/* Cards de anúncios */}
      {!loading && !error && listings.length > 0 ? (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {listings.map((listing) => {
            const whatsAppUrl = buildWhatsAppUrl(
              listing.contactPhone,
              `Olá! Vi o anúncio "${listing.title}" no Quixadá Rentals Hub e gostaria de mais informações.`
            );

            return (
              <article
                key={listing.id}
                className="flex flex-col justify-between rounded-2xl border border-slate-200 bg-white p-5 shadow-xs transition hover:border-slate-300 hover:shadow-sm"
              >
                <div className="space-y-3">
                  <div className="flex items-center justify-between gap-2">
                    <span
                      className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-semibold ${statusBadgeStyle(listing.status)}`}
                    >
                      {formatListingStatusLabel(listing.status)}
                    </span>
                    <span className="rounded-md bg-slate-100 px-2 py-0.5 text-xs font-medium uppercase text-slate-600">
                      {listing.sourceType}
                    </span>
                  </div>

                  <div>
                    <h3 className="text-base font-bold text-slate-900 leading-snug">
                      {listing.title}
                    </h3>
                    <p className="mt-1 text-2xl font-extrabold tracking-tight text-emerald-700">
                      {formatCurrencyBrl(listing.priceMonthly)}
                      <span className="ml-1 text-xs font-medium text-slate-500">
                        /mês
                      </span>
                    </p>
                  </div>

                  <div className="flex flex-wrap gap-1.5 text-xs">
                    {listing.neighborhood ? (
                      <span className="rounded-md bg-slate-100 px-2.5 py-1 font-medium text-slate-700">
                        Bairro: {listing.neighborhood}
                      </span>
                    ) : null}
                    <span className="rounded-md bg-slate-100 px-2.5 py-1 font-medium text-slate-700">
                      {formatPropertyTypeLabel(listing.propertyType)}
                    </span>
                    {listing.bedrooms !== null && listing.bedrooms !== undefined ? (
                      <span className="rounded-md bg-slate-100 px-2.5 py-1 font-medium text-slate-700">
                        {listing.bedrooms}{" "}
                        {listing.bedrooms === 1 ? "quarto" : "quartos"}
                      </span>
                    ) : null}
                  </div>

                  {listing.description ? (
                    <p className="line-clamp-3 text-sm leading-relaxed text-slate-600">
                      {listing.description}
                    </p>
                  ) : null}
                </div>

                <div className="mt-5 space-y-3 border-t border-slate-100 pt-4">
                  <div className="flex items-center justify-between text-xs text-slate-500">
                    <span>Publicado: {formatDateBr(listing.createdAt)}</span>
                    <span>Expira: {formatDateBr(listing.expiresAt)}</span>
                  </div>

                  {whatsAppUrl ? (
                    <a
                      href={whatsAppUrl}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="flex w-full items-center justify-center gap-2 rounded-xl bg-emerald-600 px-4 py-2.5 text-sm font-semibold text-white transition hover:bg-emerald-700"
                    >
                      <span>WhatsApp</span>
                      <span className="font-normal opacity-90">
                        {formatPhoneDisplay(listing.contactPhone)}
                      </span>
                    </a>
                  ) : (
                    <div className="rounded-xl bg-slate-100 px-4 py-2.5 text-center text-xs font-medium text-slate-500">
                      Telefone não informado
                    </div>
                  )}
                </div>
              </article>
            );
          })}
        </div>
      ) : null}
    </section>
  );
}
