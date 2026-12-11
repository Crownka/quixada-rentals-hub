using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Repositories;

public interface IIngestionRepository
{
    Task<Guid> CreateBatchAsync(
        string sourceType,
        string? sourceName,
        int totalItems,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default);

    Task CompleteBatchAsync(
        Guid batchId,
        string status,
        int totalItems,
        int processedItems,
        int createdItems,
        int updatedItems,
        int failedItems,
        string? errorSummary,
        DateTime finishedAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByContentHashAsync(
        string contentHash,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByExternalIdAsync(
        string sourceType,
        string externalId,
        CancellationToken cancellationToken = default);

    Task<Guid> InsertListingAsync(
        ListingRecord listing,
        CancellationToken cancellationToken = default);

    Task InsertLogAsync(
        Guid batchId,
        Guid? listingId,
        string level,
        string message,
        string? rawSnippet,
        string? detailsJson,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ListingRecord>> GetListingsAsync(
        ListingQueryFilter filter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ListingRecord>> GetActiveListingsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IngestionLogRecord>> GetLogsAsync(
        IngestionLogQueryFilter filter,
        CancellationToken cancellationToken = default);
}
