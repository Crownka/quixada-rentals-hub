-- =============================================================================
-- Quixada Rentals Hub - Schema Inicial (PostgreSQL / Neon)
-- Script idempotente para criacao das tabelas base e indices.
-- =============================================================================

-- 1. Lotes de ingestao (WhatsApp, XML, carga manual, etc.)
CREATE TABLE IF NOT EXISTS ingestion_batches (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    source_type     TEXT NOT NULL,
    source_name     TEXT,
    status          TEXT NOT NULL DEFAULT 'pending',
    total_items     INTEGER NOT NULL DEFAULT 0,
    processed_items INTEGER NOT NULL DEFAULT 0,
    created_items   INTEGER NOT NULL DEFAULT 0,
    updated_items   INTEGER NOT NULL DEFAULT 0,
    failed_items    INTEGER NOT NULL DEFAULT 0,
    error_summary   TEXT,
    started_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    finished_at     TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_ingestion_batches_status
        CHECK (status IN ('pending', 'processing', 'completed', 'failed')),
    CONSTRAINT chk_ingestion_batches_counts
        CHECK (
            total_items >= 0
            AND processed_items >= 0
            AND created_items >= 0
            AND updated_items >= 0
            AND failed_items >= 0
        )
);

CREATE INDEX IF NOT EXISTS idx_ingestion_batches_status
    ON ingestion_batches (status);

CREATE INDEX IF NOT EXISTS idx_ingestion_batches_source_created
    ON ingestion_batches (source_type, created_at DESC);

-- 2. Anuncios de aluguel em Quixada
CREATE TABLE IF NOT EXISTS listings (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    external_id     TEXT,
    source_type     TEXT NOT NULL,
    batch_id        UUID REFERENCES ingestion_batches (id) ON DELETE SET NULL,
    title           TEXT NOT NULL,
    description     TEXT,
    property_type   TEXT,
    neighborhood    TEXT,
    address         TEXT,
    price_monthly   NUMERIC(12, 2),
    condo_fee       NUMERIC(12, 2),
    bedrooms        SMALLINT,
    bathrooms       SMALLINT,
    parking_spaces  SMALLINT,
    area_sqm        NUMERIC(10, 2),
    furnished       BOOLEAN,
    contact_name    TEXT,
    contact_phone   TEXT,
    status          TEXT NOT NULL DEFAULT 'active',
    raw_payload     TEXT,
    content_hash    TEXT,
    published_at    TIMESTAMPTZ,
    expires_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_listings_status
        CHECK (status IN ('active', 'inactive', 'expired', 'archived')),
    CONSTRAINT chk_listings_non_negative_values
        CHECK (
            (price_monthly IS NULL OR price_monthly >= 0)
            AND (condo_fee IS NULL OR condo_fee >= 0)
            AND (bedrooms IS NULL OR bedrooms >= 0)
            AND (bathrooms IS NULL OR bathrooms >= 0)
            AND (parking_spaces IS NULL OR parking_spaces >= 0)
            AND (area_sqm IS NULL OR area_sqm >= 0)
        )
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_listings_source_external_id
    ON listings (source_type, external_id)
    WHERE external_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_listings_status
    ON listings (status);

CREATE INDEX IF NOT EXISTS idx_listings_neighborhood
    ON listings (neighborhood);

CREATE INDEX IF NOT EXISTS idx_listings_price_monthly
    ON listings (price_monthly);

CREATE INDEX IF NOT EXISTS idx_listings_batch_id
    ON listings (batch_id);

CREATE INDEX IF NOT EXISTS idx_listings_content_hash
    ON listings (content_hash);

CREATE INDEX IF NOT EXISTS idx_listings_expires_at
    ON listings (expires_at)
    WHERE expires_at IS NOT NULL;

-- 3. Logs detalhados por lote/anuncio durante a ingestao
CREATE TABLE IF NOT EXISTS ingestion_logs (
    id              BIGSERIAL PRIMARY KEY,
    batch_id        UUID NOT NULL REFERENCES ingestion_batches (id) ON DELETE CASCADE,
    listing_id      UUID REFERENCES listings (id) ON DELETE SET NULL,
    level           TEXT NOT NULL DEFAULT 'info',
    message         TEXT NOT NULL,
    raw_snippet     TEXT,
    details         JSONB,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_ingestion_logs_level
        CHECK (level IN ('debug', 'info', 'warning', 'error'))
);

CREATE INDEX IF NOT EXISTS idx_ingestion_logs_batch_id
    ON ingestion_logs (batch_id);

CREATE INDEX IF NOT EXISTS idx_ingestion_logs_level
    ON ingestion_logs (level);

-- 4. Historico de execucoes de jobs em segundo plano
CREATE TABLE IF NOT EXISTS job_runs (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    job_name        TEXT NOT NULL,
    status          TEXT NOT NULL DEFAULT 'running',
    started_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    finished_at     TIMESTAMPTZ,
    duration_ms     INTEGER,
    items_processed INTEGER NOT NULL DEFAULT 0,
    error_message   TEXT,
    metadata        JSONB,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_job_runs_status
        CHECK (status IN ('running', 'succeeded', 'failed')),
    CONSTRAINT chk_job_runs_non_negative
        CHECK (
            items_processed >= 0
            AND (duration_ms IS NULL OR duration_ms >= 0)
        )
);

CREATE INDEX IF NOT EXISTS idx_job_runs_name_started_at
    ON job_runs (job_name, started_at DESC);

CREATE INDEX IF NOT EXISTS idx_job_runs_status
    ON job_runs (status);
