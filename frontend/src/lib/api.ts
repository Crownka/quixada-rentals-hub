import type {
  HealthResponse,
  IngestionBatchResponse,
  IngestionLogQueryFilter,
  IngestionLogRecord,
  IngestTextRequest,
  IngestWhatsAppExportRequest,
  IngestXmlRequest,
  JobRunQueryFilter,
  JobRunRecord,
  ListEnvelope,
  ListingQueryFilter,
  ListingRecord,
} from "./types";

export const API_BASE_URL = (
  process.env.NEXT_PUBLIC_API_BASE_URL?.trim() || "http://localhost:5052"
).replace(/\/+$/, "");

export const FEED_XML_URL = `${API_BASE_URL}/api/listings/feed.xml`;
export const ADMIN_KEY_HEADER = "X-Admin-Key";
export const MAX_EXPORT_FILE_BYTES = 5 * 1024 * 1024;
export const MAX_SEARCH_QUERY_LENGTH = 200;

export class ApiError extends Error {
  readonly status?: number;
  readonly isNetworkError: boolean;

  constructor(
    message: string,
    options?: { status?: number; isNetworkError?: boolean }
  ) {
    super(message);
    this.name = "ApiError";
    this.status = options?.status;
    this.isNetworkError = options?.isNetworkError ?? false;
  }
}

function buildAdminHeaders(
  adminKey: string,
  includeJsonContentType = false
): Record<string, string> {
  const headers: Record<string, string> = {
    Accept: "application/json",
    [ADMIN_KEY_HEADER]: adminKey.trim(),
  };

  if (includeJsonContentType) {
    headers["Content-Type"] = "application/json";
  }

  return headers;
}

async function parseJsonSafe(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) {
    return null;
  }

  try {
    return JSON.parse(text) as unknown;
  } catch {
    return null;
  }
}

function extractErrorMessage(payload: unknown, fallback: string): string {
  if (payload && typeof payload === "object") {
    const obj = payload as Record<string, unknown>;
    if (typeof obj.message === "string" && obj.message.trim()) {
      return obj.message;
    }
    if (typeof obj.errorSummary === "string" && obj.errorSummary.trim()) {
      return obj.errorSummary;
    }
    if (typeof obj.errorMessage === "string" && obj.errorMessage.trim()) {
      return obj.errorMessage;
    }
  }
  return fallback;
}

async function fetchFromApi(
  path: string,
  init?: RequestInit
): Promise<{ response: Response; payload: unknown }> {
  let response: Response;

  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      ...init,
      cache: "no-store",
    });
  } catch {
    throw new ApiError(
      `Não foi possível conectar à API em ${API_BASE_URL}. Verifique se o backend .NET está rodando.`,
      { isNetworkError: true }
    );
  }

  const payload = await parseJsonSafe(response);
  return { response, payload };
}

export async function getHealth(): Promise<HealthResponse> {
  const { response, payload } = await fetchFromApi("/api/health", {
    headers: { Accept: "application/json" },
  });

  if (payload && typeof payload === "object" && "status" in payload) {
    return payload as HealthResponse;
  }

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `A API retornou erro HTTP ${response.status} ao verificar a saúde do serviço.`
      ),
      { status: response.status }
    );
  }

  return { status: "healthy", message: "API operacional." };
}

export async function getListings(
  filter: ListingQueryFilter = {}
): Promise<ListEnvelope<ListingRecord>> {
  const params = new URLSearchParams();

  if (filter.q?.trim()) {
    params.set("q", filter.q.trim());
  }
  if (filter.neighborhood?.trim()) {
    params.set("neighborhood", filter.neighborhood.trim());
  }
  if (filter.maxPrice !== undefined && !Number.isNaN(filter.maxPrice)) {
    params.set("maxPrice", String(filter.maxPrice));
  }
  if (filter.status?.trim()) {
    params.set("status", filter.status.trim());
  }

  const query = params.toString();
  const path = query ? `/api/listings?${query}` : "/api/listings";
  const { response, payload } = await fetchFromApi(path, {
    headers: { Accept: "application/json" },
  });

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao carregar anúncios (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as ListEnvelope<ListingRecord>;
}

export async function validateAdminKey(adminKey: string): Promise<void> {
  const trimmed = adminKey.trim();
  if (!trimmed) {
    throw new ApiError("Informe a chave administrativa para continuar.", {
      status: 401,
    });
  }

  const { response, payload } = await fetchFromApi("/api/logs?limit=1", {
    headers: buildAdminHeaders(trimmed),
  });

  if (response.ok) {
    return;
  }

  if (response.status === 401) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        "Acesso não autorizado: chave administrativa inválida."
      ),
      { status: 401 }
    );
  }

  if (response.status === 503) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        "Serviço temporariamente indisponível: verifique se AdminAuth:ApiKey e o banco de dados estão configurados no servidor."
      ),
      { status: 503 }
    );
  }

  throw new ApiError(
    extractErrorMessage(
      payload,
      `Não foi possível validar a chave administrativa (HTTP ${response.status}).`
    ),
    { status: response.status }
  );
}

export async function ingestText(
  request: IngestTextRequest,
  adminKey: string
): Promise<IngestionBatchResponse> {
  const { response, payload } = await fetchFromApi("/api/ingest/text", {
    method: "POST",
    headers: buildAdminHeaders(adminKey, true),
    body: JSON.stringify(request),
  });

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao importar mensagens de texto (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as IngestionBatchResponse;
}

export async function ingestWhatsAppExportText(
  request: IngestWhatsAppExportRequest,
  adminKey: string
): Promise<IngestionBatchResponse> {
  const { response, payload } = await fetchFromApi(
    "/api/ingest/whatsapp-export",
    {
      method: "POST",
      headers: buildAdminHeaders(adminKey, true),
      body: JSON.stringify(request),
    }
  );

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao importar exportação do WhatsApp (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as IngestionBatchResponse;
}

export async function ingestWhatsAppExportFile(
  file: File,
  sourceName: string | undefined,
  adminKey: string
): Promise<IngestionBatchResponse> {
  if (file.size > MAX_EXPORT_FILE_BYTES) {
    throw new ApiError(
      "O arquivo excede o limite de 5 MB. Divida a exportação em partes menores.",
      { status: 413 }
    );
  }

  const formData = new FormData();
  formData.append("file", file);
  if (sourceName?.trim()) {
    formData.append("sourceName", sourceName.trim());
  }

  // Não definir Content-Type manualmente para que o navegador inclua multipart/form-data com boundary.
  const { response, payload } = await fetchFromApi(
    "/api/ingest/whatsapp-export",
    {
      method: "POST",
      headers: buildAdminHeaders(adminKey, false),
      body: formData,
    }
  );

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao importar arquivo .txt do WhatsApp (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as IngestionBatchResponse;
}

export async function ingestXml(
  request: IngestXmlRequest,
  adminKey: string
): Promise<IngestionBatchResponse> {
  const { response, payload } = await fetchFromApi("/api/ingest/xml", {
    method: "POST",
    headers: buildAdminHeaders(adminKey, true),
    body: JSON.stringify(request),
  });

  // Quando o XML é malformado ou inválido, a API retorna 400 com IngestionBatchResponse completo (status: "failed").
  if (
    response.status === 400 &&
    payload &&
    typeof payload === "object" &&
    "batchId" in payload
  ) {
    return payload as IngestionBatchResponse;
  }

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao importar XML (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as IngestionBatchResponse;
}

export async function getLogs(
  filter: IngestionLogQueryFilter = {},
  adminKey: string
): Promise<ListEnvelope<IngestionLogRecord>> {
  const params = new URLSearchParams();

  if (filter.level?.trim()) {
    params.set("level", filter.level.trim());
  }
  if (filter.batchId?.trim()) {
    params.set("batchId", filter.batchId.trim());
  }
  if (filter.limit !== undefined && filter.limit > 0) {
    params.set("limit", String(filter.limit));
  }

  const query = params.toString();
  const path = query ? `/api/logs?${query}` : "/api/logs";
  const { response, payload } = await fetchFromApi(path, {
    headers: buildAdminHeaders(adminKey),
  });

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao carregar logs de ingestão (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as ListEnvelope<IngestionLogRecord>;
}

export async function getJobRuns(
  filter: JobRunQueryFilter = {},
  adminKey: string
): Promise<ListEnvelope<JobRunRecord>> {
  const params = new URLSearchParams();

  if (filter.jobName?.trim()) {
    params.set("jobName", filter.jobName.trim());
  }
  if (filter.limit !== undefined && filter.limit > 0) {
    params.set("limit", String(filter.limit));
  }

  const query = params.toString();
  const path = query ? `/api/jobs/runs?${query}` : "/api/jobs/runs";
  const { response, payload } = await fetchFromApi(path, {
    headers: buildAdminHeaders(adminKey),
  });

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao carregar histórico de jobs (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as ListEnvelope<JobRunRecord>;
}

export async function triggerExpireListings(
  adminKey: string
): Promise<JobRunRecord> {
  const { response, payload } = await fetchFromApi("/api/jobs/expire-listings", {
    method: "POST",
    headers: buildAdminHeaders(adminKey),
  });

  // Se o job falhar e ainda assim gravar JobRunRecord (HTTP 500), devolvemos o resumo para exibição.
  if (
    response.status === 500 &&
    payload &&
    typeof payload === "object" &&
    "jobName" in payload
  ) {
    return payload as JobRunRecord;
  }

  if (!response.ok) {
    throw new ApiError(
      extractErrorMessage(
        payload,
        `Erro ao executar rotina de expiração (HTTP ${response.status}).`
      ),
      { status: response.status }
    );
  }

  return payload as JobRunRecord;
}
