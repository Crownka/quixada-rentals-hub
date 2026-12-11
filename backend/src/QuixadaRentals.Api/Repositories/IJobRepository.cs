using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Repositories;

public interface IJobRepository
{
    Task<Guid> CreateJobRunAsync(
        string jobName,
        DateTime startedAtUtc,
        string? metadataJson,
        CancellationToken cancellationToken = default);

    Task CompleteJobRunAsync(
        Guid jobRunId,
        string status,
        DateTime finishedAtUtc,
        int durationMs,
        int itemsProcessed,
        string? errorMessage,
        string? metadataJson,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ExpireActiveListingsAsync(
        DateTime referenceUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobRunRecord>> GetJobRunsAsync(
        JobRunQueryFilter filter,
        CancellationToken cancellationToken = default);
}
