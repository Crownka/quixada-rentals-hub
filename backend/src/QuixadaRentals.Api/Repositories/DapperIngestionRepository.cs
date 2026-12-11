using System.Text;
using Dapper;
using QuixadaRentals.Api.Database;
using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Repositories;

public sealed class DapperIngestionRepository : IIngestionRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public DapperIngestionRepository(IDbConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<Guid> CreateBatchAsync(
        string sourceType,
        string? sourceName,
        int totalItems,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO ingestion_batches (
                source_type,
                source_name,
                status,
                total_items,
                started_at
            )
            VALUES (
                @SourceType,
                @SourceName,
                'processing',
                @TotalItems,
                @StartedAtUtc
            )
            RETURNING id;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new
            {
                SourceType = sourceType,
                SourceName = sourceName,
                TotalItems = totalItems,
                StartedAtUtc = EnsureUtc(startedAtUtc)
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<Guid>(command);
    }

    public async Task CompleteBatchAsync(
        Guid batchId,
        string status,
        int totalItems,
        int processedItems,
        int createdItems,
        int updatedItems,
        int failedItems,
        string? errorSummary,
        DateTime finishedAtUtc,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE ingestion_batches
            SET status = @Status,
                total_items = @TotalItems,
                processed_items = @ProcessedItems,
                created_items = @CreatedItems,
                updated_items = @UpdatedItems,
                failed_items = @FailedItems,
                error_summary = @ErrorSummary,
                finished_at = @FinishedAtUtc
            WHERE id = @BatchId;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new
            {
                BatchId = batchId,
                Status = status,
                TotalItems = totalItems,
                ProcessedItems = processedItems,
                CreatedItems = createdItems,
                UpdatedItems = updatedItems,
                FailedItems = failedItems,
                ErrorSummary = errorSummary,
                FinishedAtUtc = EnsureUtc(finishedAtUtc)
            },
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }

    public async Task<bool> ExistsByContentHashAsync(
        string contentHash,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM listings
                WHERE content_hash = @ContentHash
            );
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new { ContentHash = contentHash },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<bool>(command);
    }

    public async Task<bool> ExistsByExternalIdAsync(
        string sourceType,
        string externalId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM listings
                WHERE source_type = @SourceType
                  AND external_id = @ExternalId
            );
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new { SourceType = sourceType, ExternalId = externalId },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<bool>(command);
    }

    public async Task<Guid> InsertListingAsync(
        ListingRecord listing,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO listings (
                external_id,
                source_type,
                batch_id,
                title,
                description,
                property_type,
                neighborhood,
                address,
                price_monthly,
                condo_fee,
                bedrooms,
                bathrooms,
                parking_spaces,
                area_sqm,
                furnished,
                contact_name,
                contact_phone,
                status,
                raw_payload,
                content_hash,
                published_at,
                expires_at,
                created_at,
                updated_at
            )
            VALUES (
                @ExternalId,
                @SourceType,
                @BatchId,
                @Title,
                @Description,
                @PropertyType,
                @Neighborhood,
                @Address,
                @PriceMonthly,
                @CondoFee,
                @Bedrooms,
                @Bathrooms,
                @ParkingSpaces,
                @AreaSqm,
                @Furnished,
                @ContactName,
                @ContactPhone,
                @Status,
                @RawPayload,
                @ContentHash,
                @PublishedAt,
                @ExpiresAt,
                @CreatedAt,
                @UpdatedAt
            )
            RETURNING id;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new
            {
                listing.ExternalId,
                listing.SourceType,
                listing.BatchId,
                listing.Title,
                listing.Description,
                listing.PropertyType,
                listing.Neighborhood,
                listing.Address,
                listing.PriceMonthly,
                listing.CondoFee,
                listing.Bedrooms,
                listing.Bathrooms,
                listing.ParkingSpaces,
                listing.AreaSqm,
                listing.Furnished,
                listing.ContactName,
                listing.ContactPhone,
                listing.Status,
                listing.RawPayload,
                listing.ContentHash,
                PublishedAt = EnsureUtcNullable(listing.PublishedAt),
                ExpiresAt = EnsureUtcNullable(listing.ExpiresAt),
                CreatedAt = EnsureUtc(listing.CreatedAt),
                UpdatedAt = EnsureUtc(listing.UpdatedAt)
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<Guid>(command);
    }

    public async Task InsertLogAsync(
        Guid batchId,
        Guid? listingId,
        string level,
        string message,
        string? rawSnippet,
        string? detailsJson,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO ingestion_logs (
                batch_id,
                listing_id,
                level,
                message,
                raw_snippet,
                details
            )
            VALUES (
                @BatchId,
                @ListingId,
                @Level,
                @Message,
                @RawSnippet,
                CAST(@Details AS jsonb)
            );
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new
            {
                BatchId = batchId,
                ListingId = listingId,
                Level = level,
                Message = message,
                RawSnippet = rawSnippet,
                Details = detailsJson
            },
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }

    public async Task<IReadOnlyList<ListingRecord>> GetListingsAsync(
        ListingQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        var sql = new StringBuilder("""
            SELECT
                id,
                external_id,
                source_type,
                batch_id,
                title,
                description,
                property_type,
                neighborhood,
                address,
                price_monthly,
                condo_fee,
                bedrooms,
                bathrooms,
                parking_spaces,
                area_sqm,
                furnished,
                contact_name,
                contact_phone,
                status,
                raw_payload,
                content_hash,
                published_at,
                expires_at,
                created_at,
                updated_at
            FROM listings
            WHERE 1 = 1
            """);

        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(filter.Neighborhood))
        {
            sql.AppendLine(" AND neighborhood ILIKE @Neighborhood");
            parameters.Add("Neighborhood", $"%{filter.Neighborhood.Trim()}%");
        }

        if (filter.MaxPrice.HasValue)
        {
            sql.AppendLine(" AND price_monthly IS NOT NULL AND price_monthly <= @MaxPrice");
            parameters.Add("MaxPrice", filter.MaxPrice.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            sql.AppendLine(" AND status = @Status");
            parameters.Add("Status", filter.Status.Trim().ToLowerInvariant());
        }

        var searchTerms = ListingSearchSqlBuilder.Tokenize(filter.Query);
        if (searchTerms.Count > 0)
        {
            var searchClause = ListingSearchSqlBuilder.Build(searchTerms);
            sql.AppendLine($" AND {searchClause.Sql}");

            foreach (var (name, value) in searchClause.Parameters)
            {
                parameters.Add(name, value);
            }
        }

        sql.AppendLine(" ORDER BY created_at DESC;");

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql.ToString(), parameters, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<ListingRecord>(command);

        return rows.ToList();
    }

    public Task<IReadOnlyList<ListingRecord>> GetActiveListingsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetListingsAsync(new ListingQueryFilter { Status = "active" }, cancellationToken);
    }

    public async Task<IReadOnlyList<IngestionLogRecord>> GetLogsAsync(
        IngestionLogQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        var sql = new StringBuilder("""
            SELECT
                id,
                batch_id,
                listing_id,
                level,
                message,
                raw_snippet,
                details::text AS details,
                created_at
            FROM ingestion_logs
            WHERE 1 = 1
            """);

        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(filter.Level))
        {
            sql.AppendLine(" AND level = @Level");
            parameters.Add("Level", filter.Level.Trim().ToLowerInvariant());
        }

        if (filter.BatchId.HasValue)
        {
            sql.AppendLine(" AND batch_id = @BatchId");
            parameters.Add("BatchId", filter.BatchId.Value);
        }

        var clampedLimit = Math.Clamp(filter.Limit, 1, 200);
        sql.AppendLine(" ORDER BY created_at DESC, id DESC LIMIT @Limit;");
        parameters.Add("Limit", clampedLimit);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql.ToString(), parameters, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<IngestionLogRecord>(command);

        return rows.ToList();
    }

    private static DateTime EnsureUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    private static DateTime? EnsureUtcNullable(DateTime? value)
    {
        return value.HasValue ? EnsureUtc(value.Value) : null;
    }
}
