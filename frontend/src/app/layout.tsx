import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "Quixadá Rentals Hub — Central de Aluguéis",
  description:
    "Painel de centralização, ingestão e monitoramento de anúncios de aluguel em Quixadá-CE.",
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="pt-BR" className="h-full antialiased">
      <body className="min-h-full bg-slate-50 text-slate-900">
        {children}
      </body>
    </html>
  );
}
