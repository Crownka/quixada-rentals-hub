export type ListingStatus = "active" | "inactive" | "expired" | "archived";

export type LogLevel = "debug" | "info" | "warning" | "error";

export type JobRunStatus = "running" | "succeeded" | "failed";

export interface ListEnvelope<T> {
  total: number;
  items: T[];
}

export interface ListingRecord {
  id: string;
  externalId: string | null;
  sourceType: string;
  batchId: string | null;
  title: string;
  description: string | null;
  propertyType: string | null;
  neighborhood: string | null;
  address: string | null;
  priceMonthly: number | null;
  condoFee: number | null;
  bedrooms: number | null;
  bathrooms: number | null;
  parkingSpaces: number | null;
  areaSqm: number | null;
  furnished: boolean | null;
  contactName: string | null;
  contactPhone: string | null;
  status: ListingStatus | string;
  rawPayload: string | null;
  contentHash: string | null;
  publishedAt: string | null;
  expiresAt: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ListingQueryFilter {
  q?: string;
  neighborhood?: string;
  maxPrice?: number;
  status?: string;
}

export interface IngestTextRequest {
  text?: string;
  messages?: string[];
  sourceName?: string;
}

export interface IngestWhatsAppExportRequest {
  text?: string;
  sourceName?: string;
}

export interface IngestXmlRequest {
  xml?: string;
  sourceName?: string;
}

export interface IngestionItemOutcome {
  index: number;
  status: "created" | "duplicate" | "failed" | string;
  listingId: string | null;
  contentHash: string | null;
  message: string;
}

export interface IngestionBatchResponse {
  batchId: string;
  sourceType: string;
  status: "pending" | "processing" | "completed" | "failed" | "ignored" | string;
  totalItems: number;
  processedItems: number;
  createdItems: number;
  duplicateItems: number;
  failedItems: number;
  ignoredItems: number;
  errorSummary: string | null;
  items: IngestionItemOutcome[];
}

export interface IngestionLogRecord {
  id: number;
  batchId: string;
  listingId: string | null;
  level: LogLevel | string;
  message: string;
  rawSnippet: string | null;
  details: string | null;
  createdAt: string;
}

export interface IngestionLogQueryFilter {
  level?: string;
  batchId?: string;
  limit?: number;
}

export interface JobRunRecord {
  id: string;
  jobName: string;
  status: JobRunStatus | string;
  startedAt: string;
  finishedAt: string | null;
  durationMs: number | null;
  itemsProcessed: number;
  errorMessage: string | null;
  metadata: string | null;
  createdAt: string;
}

export interface JobRunQueryFilter {
  jobName?: string;
  limit?: number;
}

export interface HealthResponse {
  status: "healthy" | "unhealthy" | string;
  message: string;
  database?: {
    status: string;
    latencyMs?: number;
    serverTimeUtc?: string;
  };
  checkedAtUtc?: string;
}
