"use client";

import { FormEvent, useCallback, useEffect, useState } from "react";
import { ApiError, getListings, MAX_SEARCH_QUERY_LENGTH } from "@/lib/api";
import {
  buildWhatsAppUrl,
  formatCurrencyBrl,
  formatDateBr,
  formatPhoneDisplay,
  formatPropertyTypeLabel,
} from "@/lib/formatters";
import type { ListingRecord } from "@/lib/types";
import { StatusBanner } from "./StatusBanner";

const QUICK_NEIGHBORHOODS = [
  "Centro",
  "Planalto Universitário",
  "Combate",
  "Irajá",
  "Campo Novo",
];

export function ListingsSection() {
  const [query, setQuery] = useState("");
  const [neighborhood, setNeighborhood] = useState("");
  const [maxPrice, setMaxPrice] = useState("");
  const [appliedFilters, setAppliedFilters] = useState({
    q: "",
    neighborhood: "",
    maxPrice: "",
    refreshTick: 0,
  });

  const [listings, setListings] = useState<ListingRecord[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const triggerReload = useCallback(
    (next: { q: string; neighborhood: string; maxPrice: string }) => {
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
      q: appliedFilters.q.trim() || undefined,
      neighborhood: appliedFilters.neighborhood.trim() || undefined,
      maxPrice:
        parsedMaxPrice !== undefined && !Number.isNaN(parsedMaxPrice)
          ? parsedMaxPrice
          : undefined,
      status: "active",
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
    triggerReload({ q: query, neighborhood, maxPrice });
  }

  function handleReset() {
    setQuery("");
    setNeighborhood("");
    setMaxPrice("");
    triggerReload({ q: "", neighborhood: "", maxPrice: "" });
  }

  function handleQuickNeighborhood(selected: string) {
    const nextValue =
      neighborhood.toLowerCase() === selected.toLowerCase() ? "" : selected;
    setNeighborhood(nextValue);
    triggerReload({ q: query, neighborhood: nextValue, maxPrice });
  }

  const hasActiveFilters = Boolean(
    appliedFilters.q.trim() ||
      appliedFilters.neighborhood.trim() ||
      appliedFilters.maxPrice.trim()
  );

  return (
    <section className="space-y-6">
      {/* Cabeçalho da busca */}
      <div className="space-y-2">
        <h2 className="text-2xl font-extrabold tracking-tight text-slate-900 sm:text-3xl">
          Encontre imóveis para alugar em Quixadá
        </h2>
        <p className="text-sm text-slate-600 sm:text-base">
          Pesquise por palavras-chave, bairro ou valor máximo e fale diretamente com o anunciante no WhatsApp.
        </p>
      </div>

      {/* Buscador principal + filtros rápidos */}
      <form
        onSubmit={handleSubmit}
        className="space-y-4 rounded-2xl border border-slate-200 bg-white p-4 shadow-xs sm:p-5"
      >
        {/* Campo de busca livre em destaque */}
        <div className="space-y-1.5">
          <label
            htmlFor="public-search-q"
            className="block text-xs font-semibold uppercase tracking-wide text-slate-600"
          >
            O que você está procurando?
          </label>
          <div className="flex flex-col gap-2 sm:flex-row">
            <input
              id="public-search-q"
              type="search"
              maxLength={MAX_SEARCH_QUERY_LENGTH}
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Ex.: kitnet perto da UFC, água inclusa, Combate, 2 quartos..."
              className="flex-1 rounded-xl border border-slate-300 bg-slate-50/60 px-4 py-3 text-sm text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:bg-white focus:outline-none focus:ring-2 focus:ring-emerald-200 sm:text-base"
            />
            <button
              type="submit"
              disabled={loading}
              className="shrink-0 rounded-xl bg-emerald-600 px-6 py-3 text-sm font-semibold text-white shadow-xs transition hover:bg-emerald-700 disabled:opacity-50 cursor-pointer"
            >
              {loading ? "Buscando..." : "Buscar"}
            </button>
          </div>
        </div>

        {/* Filtros complementares */}
        <div className="grid grid-cols-1 gap-3 border-t border-slate-100 pt-4 sm:grid-cols-2 lg:grid-cols-3">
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

          <div className="flex items-end gap-2 sm:col-span-2 lg:col-span-1">
            <button
              type="button"
              onClick={() => triggerReload({ q: query, neighborhood, maxPrice })}
              disabled={loading}
              className="flex-1 rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
            >
              Atualizar
            </button>
            {hasActiveFilters || query || neighborhood || maxPrice ? (
              <button
                type="button"
                onClick={handleReset}
                disabled={loading}
                className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
              >
                Limpar filtros
              </button>
            ) : null}
          </div>
        </div>

        {/* Atalhos rápidos de bairros */}
        <div className="flex flex-wrap items-center gap-2 pt-1">
          <span className="text-xs font-medium text-slate-500">
            Bairros populares:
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
          title="Não foi possível carregar os anúncios"
          message={error}
          actionLabel="Tentar novamente"
          onAction={() => triggerReload({ q: query, neighborhood, maxPrice })}
        />
      ) : null}

      {/* Contagem */}
      {!error && !loading ? (
        <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-slate-600">
          <span>
            <strong className="font-semibold text-slate-900">{total}</strong>{" "}
            {total === 1
              ? "imóvel disponível encontrado"
              : "imóveis disponíveis encontrados"}
          </span>
          {appliedFilters.q.trim() ? (
            <span className="text-xs text-slate-500">
              Busca ativa: &ldquo;{appliedFilters.q.trim()}&rdquo;
            </span>
          ) : null}
        </div>
      ) : null}

      {/* Skeleton de carregamento */}
      {loading ? (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {Array.from({ length: 6 }).map((_, idx) => (
            <div
              key={idx}
              className="h-56 animate-pulse rounded-2xl border border-slate-200 bg-white p-5"
            >
              <div className="h-5 w-3/4 rounded bg-slate-200" />
              <div className="mt-3 h-7 w-1/3 rounded bg-slate-200" />
              <div className="mt-4 flex gap-2">
                <div className="h-5 w-20 rounded bg-slate-100" />
                <div className="h-5 w-16 rounded bg-slate-100" />
              </div>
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
            Nenhum imóvel encontrado
          </h3>
          <p className="mt-1 text-sm text-slate-600">
            {hasActiveFilters
              ? "Tente usar menos palavras-chave ou limpar os filtros de bairro e preço."
              : "Ainda não há anúncios ativos disponíveis no momento."}
          </p>
          {hasActiveFilters ? (
            <div className="mt-5 flex justify-center">
              <button
                type="button"
                onClick={handleReset}
                className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-semibold text-white hover:bg-slate-800 cursor-pointer"
              >
                Limpar filtros e ver todos
              </button>
            </div>
          ) : null}
        </div>
      ) : null}

      {/* Cards de anúncios */}
      {!loading && !error && listings.length > 0 ? (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {listings.map((listing) => {
            const hasPrice =
              listing.priceMonthly !== null &&
              listing.priceMonthly !== undefined;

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
                  <div>
                    <h3 className="text-base font-bold leading-snug text-slate-900">
                      {listing.title}
                    </h3>
                    <p className="mt-1.5 text-2xl font-extrabold tracking-tight text-emerald-700">
                      {hasPrice ? (
                        <>
                          {formatCurrencyBrl(listing.priceMonthly)}
                          <span className="ml-1 text-xs font-medium text-slate-500">
                            /mês
                          </span>
                        </>
                      ) : (
                        <span className="text-xl font-bold text-slate-800">
                          A combinar
                        </span>
                      )}
                    </p>
                  </div>

                  <div className="flex flex-wrap gap-1.5 text-xs">
                    {listing.neighborhood ? (
                      <span className="rounded-md bg-emerald-50 px-2.5 py-1 font-medium text-emerald-800">
                        {listing.neighborhood}
                      </span>
                    ) : null}
                    <span className="rounded-md bg-slate-100 px-2.5 py-1 font-medium text-slate-700">
                      {formatPropertyTypeLabel(listing.propertyType)}
                    </span>
                    {listing.bedrooms !== null &&
                    listing.bedrooms !== undefined ? (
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
                    <span>
                      Publicado em {formatDateBr(listing.publishedAt ?? listing.createdAt)}
                    </span>
                    {listing.contactName ? (
                      <span
                        className="max-w-[140px] truncate text-slate-600"
                        title={listing.contactName}
                      >
                        {listing.contactName}
                      </span>
                    ) : null}
                  </div>

                  {whatsAppUrl ? (
                    <a
                      href={whatsAppUrl}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="flex w-full items-center justify-center gap-2 rounded-xl bg-emerald-600 px-4 py-2.5 text-sm font-semibold text-white transition hover:bg-emerald-700"
                    >
                      <span>Falar no WhatsApp</span>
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
