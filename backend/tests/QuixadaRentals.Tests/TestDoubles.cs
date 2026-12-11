using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Repositories;

namespace QuixadaRentals.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

internal sealed class InMemoryIngestionRepository : IIngestionRepository
{
    private long _nextLogId = 1;

    public List<IngestionBatchRecord> Batches { get; } = [];
    public List<ListingRecord> Listings { get; } = [];
    public List<IngestionLogRecord> Logs { get; } = [];

    public void SeedListing(ListingRecord listing) => Listings.Add(listing);

    public Task<Guid> CreateBatchAsync(
        string sourceType,
        string? sourceName,
        int totalItems,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        Batches.Add(new IngestionBatchRecord
        {
            Id = id,
            SourceType = sourceType,
            SourceName = sourceName,
            Status = "processing",
            TotalItems = totalItems,
            StartedAt = startedAtUtc,
            CreatedAt = startedAtUtc
        });
        return Task.FromResult(id);
    }

    public Task CompleteBatchAsync(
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
        var batch = Batches.Single(b => b.Id == batchId);
        batch.Status = status;
        batch.TotalItems = totalItems;
        batch.ProcessedItems = processedItems;
        batch.CreatedItems = createdItems;
        batch.UpdatedItems = updatedItems;
        batch.FailedItems = failedItems;
        batch.ErrorSummary = errorSummary;
        batch.FinishedAt = finishedAtUtc;
        return Task.CompletedTask;
    }

    public Task<bool> ExistsByContentHashAsync(string contentHash, CancellationToken cancellationToken = default)
    {
        var exists = Listings.Any(l =>
            string.Equals(l.ContentHash, contentHash, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(exists);
    }

    public Task<bool> ExistsByExternalIdAsync(
        string sourceType,
        string externalId,
        CancellationToken cancellationToken = default)
    {
        var exists = Listings.Any(l =>
            string.Equals(l.SourceType, sourceType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(l.ExternalId, externalId, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(exists);
    }

    public Task<Guid> InsertListingAsync(ListingRecord listing, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        listing.Id = id;
        Listings.Add(listing);
        return Task.FromResult(id);
    }

    public Task InsertLogAsync(
        Guid batchId,
        Guid? listingId,
        string level,
        string message,
        string? rawSnippet,
        string? detailsJson,
        CancellationToken cancellationToken = default)
    {
        Logs.Add(new IngestionLogRecord
        {
            Id = _nextLogId++,
            BatchId = batchId,
            ListingId = listingId,
            Level = level,
            Message = message,
            RawSnippet = rawSnippet,
            Details = detailsJson,
            CreatedAt = DateTime.UtcNow
        });
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ListingRecord>> GetListingsAsync(
        ListingQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<ListingRecord> query = Listings;

        if (!string.IsNullOrWhiteSpace(filter.Neighborhood))
        {
            query = query.Where(l =>
                l.Neighborhood?.Contains(filter.Neighborhood, StringComparison.OrdinalIgnoreCase) == true);
        }

        if (filter.MaxPrice.HasValue)
        {
            query = query.Where(l => l.PriceMonthly.HasValue && l.PriceMonthly.Value <= filter.MaxPrice.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            query = query.Where(l =>
                string.Equals(l.Status, filter.Status, StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult<IReadOnlyList<ListingRecord>>(query.OrderByDescending(l => l.CreatedAt).ToList());
    }

    public Task<IReadOnlyList<ListingRecord>> GetActiveListingsAsync(CancellationToken cancellationToken = default)
    {
        return GetListingsAsync(new ListingQueryFilter { Status = "active" }, cancellationToken);
    }

    public Task<IReadOnlyList<IngestionLogRecord>> GetLogsAsync(
        IngestionLogQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<IngestionLogRecord> query = Logs;

        if (!string.IsNullOrWhiteSpace(filter.Level))
        {
            query = query.Where(l => string.Equals(l.Level, filter.Level, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.BatchId.HasValue)
        {
            query = query.Where(l => l.BatchId == filter.BatchId.Value);
        }

        return Task.FromResult<IReadOnlyList<IngestionLogRecord>>(
            query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id).Take(filter.Limit).ToList());
    }
}
