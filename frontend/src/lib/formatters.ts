const currencyFormatter = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
});

const dateTimeFormatter = new Intl.DateTimeFormat("pt-BR", {
  dateStyle: "short",
  timeStyle: "short",
});

const shortDateFormatter = new Intl.DateTimeFormat("pt-BR", {
  dateStyle: "short",
});

export function formatCurrencyBrl(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return "A combinar";
  }
  return currencyFormatter.format(value);
}

export function formatDateTimeBr(isoDate: string | null | undefined): string {
  if (!isoDate) {
    return "—";
  }
  const date = new Date(isoDate);
  if (Number.isNaN(date.getTime())) {
    return "—";
  }
  return dateTimeFormatter.format(date);
}

export function formatDateBr(isoDate: string | null | undefined): string {
  if (!isoDate) {
    return "—";
  }
  const date = new Date(isoDate);
  if (Number.isNaN(date.getTime())) {
    return "—";
  }
  return shortDateFormatter.format(date);
}

export function normalizeDigitsForWhatsApp(rawPhone: string | null | undefined): string | null {
  if (!rawPhone) {
    return null;
  }

  let digits = rawPhone.replace(/\D/g, "");
  if (!digits) {
    return null;
  }

  // Remove zero inicial de DDD (ex.: 088999991234)
  if ((digits.length === 11 || digits.length === 12) && digits.startsWith("0")) {
    digits = digits.slice(1);
  }

  // Já possui código do país 55 (12 dígitos fixo ou 13 dígitos celular)
  if (digits.startsWith("55") && (digits.length === 12 || digits.length === 13)) {
    return digits;
  }

  // DDD + número nacional (10 ou 11 dígitos)
  if (digits.length === 10 || digits.length === 11) {
    return `55${digits}`;
  }

  // Celular local de 9 dígitos sem DDD (assume DDD 88 de Quixadá-CE)
  if (digits.length === 9 && digits.startsWith("9")) {
    return `5588${digits}`;
  }

  // Fallback seguro sem duplicar o prefixo 55
  return digits.startsWith("55") ? digits : `55${digits}`;
}

export function buildWhatsAppUrl(
  rawPhone: string | null | undefined,
  prefilledMessage?: string
): string | null {
  const digits = normalizeDigitsForWhatsApp(rawPhone);
  if (!digits) {
    return null;
  }

  const baseUrl = `https://wa.me/${digits}`;
  if (!prefilledMessage?.trim()) {
    return baseUrl;
  }

  return `${baseUrl}?text=${encodeURIComponent(prefilledMessage.trim())}`;
}

export function formatPhoneDisplay(rawPhone: string | null | undefined): string {
  if (!rawPhone) {
    return "Sem telefone";
  }

  let digits = rawPhone.replace(/\D/g, "");
  if (digits.startsWith("55") && (digits.length === 12 || digits.length === 13)) {
    digits = digits.slice(2);
  }
  if ((digits.length === 11 || digits.length === 12) && digits.startsWith("0")) {
    digits = digits.slice(1);
  }

  if (digits.length === 11) {
    return `(${digits.slice(0, 2)}) ${digits.slice(2, 7)}-${digits.slice(7)}`;
  }

  if (digits.length === 10) {
    return `(${digits.slice(0, 2)}) ${digits.slice(2, 6)}-${digits.slice(6)}`;
  }

  return rawPhone;
}

export function formatPropertyTypeLabel(propertyType: string | null | undefined): string {
  switch (propertyType?.toLowerCase()) {
    case "casa":
      return "Casa";
    case "apartamento":
      return "Apartamento";
    case "kitnet":
      return "Kitnet";
    case "quarto":
      return "Quarto";
    case "ponto_comercial":
      return "Ponto comercial";
    default:
      return "Imóvel";
  }
}

export function formatListingStatusLabel(status: string | null | undefined): string {
  switch (status?.toLowerCase()) {
    case "active":
      return "Ativo";
    case "expired":
      return "Expirado";
    case "inactive":
      return "Inativo";
    case "archived":
      return "Arquivado";
    default:
      return status || "Desconhecido";
  }
}

export function formatJobStatusLabel(status: string | null | undefined): string {
  switch (status?.toLowerCase()) {
    case "succeeded":
      return "Sucesso";
    case "failed":
      return "Falhou";
    case "running":
      return "Em execução";
    default:
      return status || "Desconhecido";
  }
}

export function shortenUuid(id: string | null | undefined): string {
  if (!id) {
    return "—";
  }
  return id.length > 8 ? `${id.slice(0, 8)}…` : id;
}
