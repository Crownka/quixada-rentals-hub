import type {
  HealthResponse,
  IngestionBatchResponse,
  IngestionLogQueryFilter,
  IngestionLogRecord,
  IngestTextRequest,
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
  const { response, payload } = await fetchFromApi("/api/health");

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
  const { response, payload } = await fetchFromApi(path);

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

export async function ingestText(
  request: IngestTextRequest
): Promise<IngestionBatchResponse> {
  const { response, payload } = await fetchFromApi("/api/ingest/text", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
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

export async function ingestXml(
  request: IngestXmlRequest
): Promise<IngestionBatchResponse> {
  const { response, payload } = await fetchFromApi("/api/ingest/xml", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(request),
  });

  // Quando o XML é malformado ou inválido, a API retorna 400 com IngestionBatchResponse completo (status: "failed")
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
  filter: IngestionLogQueryFilter = {}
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
  const { response, payload } = await fetchFromApi(path);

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
  filter: JobRunQueryFilter = {}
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
  const { response, payload } = await fetchFromApi(path);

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

export async function triggerExpireListings(): Promise<JobRunRecord> {
  const { response, payload } = await fetchFromApi("/api/jobs/expire-listings", {
    method: "POST",
  });

  // Se o job falhar e ainda assim gravar JobRunRecord (HTTP 500), devolvemos o resumo para exibição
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
