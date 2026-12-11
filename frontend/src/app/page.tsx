import Link from "next/link";
import { ListingsSection } from "@/components/ListingsSection";

export default function HomePage() {
  return (
    <div className="min-h-screen flex flex-col">
      {/* Cabeçalho público limpo */}
      <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
          <Link href="/" className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-600 text-sm font-black text-white shadow-xs">
              QR
            </div>
            <div>
              <h1 className="text-lg font-extrabold tracking-tight text-slate-900">
                Quixadá Rentals Hub
              </h1>
              <p className="text-xs text-slate-500">
                Aluguéis em Quixadá-CE
              </p>
            </div>
          </Link>

          <Link
            href="/admin"
            className="text-xs font-medium text-slate-500 transition hover:text-slate-900"
          >
            Área administrativa
          </Link>
        </div>
      </header>

      {/* Buscador público */}
      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 sm:px-6">
        <ListingsSection />
      </main>

      {/* Rodapé discreto */}
      <footer className="border-t border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl flex-col gap-2 px-4 py-4 text-xs text-slate-500 sm:flex-row sm:items-center sm:justify-between sm:px-6">
          <span>Quixadá Rentals Hub • Buscador de aluguéis em Quixadá-CE</span>
          <Link
            href="/admin"
            className="font-medium text-slate-500 underline-offset-2 transition hover:text-slate-800 hover:underline"
          >
            Área administrativa
          </Link>
        </div>
      </footer>
    </div>
  );
}
