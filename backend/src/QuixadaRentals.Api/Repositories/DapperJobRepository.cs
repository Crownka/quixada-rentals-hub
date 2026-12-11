using System.Text;
using Dapper;
using QuixadaRentals.Api.Database;
using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Repositories;

public sealed class DapperJobRepository : IJobRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public DapperJobRepository(IDbConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<Guid> CreateJobRunAsync(
        string jobName,
        DateTime startedAtUtc,
        string? metadataJson,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO job_runs (
                job_name,
                status,
                started_at,
                metadata
            )
            VALUES (
                @JobName,
                'running',
                @StartedAtUtc,
                CAST(@Metadata AS jsonb)
            )
            RETURNING id;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new
            {
                JobName = jobName,
                StartedAtUtc = EnsureUtc(startedAtUtc),
                Metadata = metadataJson
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<Guid>(command);
    }

    public async Task CompleteJobRunAsync(
        Guid jobRunId,
        string status,
        DateTime finishedAtUtc,
        int durationMs,
        int itemsProcessed,
        string? errorMessage,
        string? metadataJson,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE job_runs
            SET status = @Status,
                finished_at = @FinishedAtUtc,
                duration_ms = @DurationMs,
                items_processed = @ItemsProcessed,
                error_message = @ErrorMessage,
                metadata = CAST(@Metadata AS jsonb)
            WHERE id = @JobRunId;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new
            {
                JobRunId = jobRunId,
                Status = status,
                FinishedAtUtc = EnsureUtc(finishedAtUtc),
                DurationMs = Math.Max(0, durationMs),
                ItemsProcessed = Math.Max(0, itemsProcessed),
                ErrorMessage = errorMessage,
                Metadata = metadataJson
            },
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }

    public async Task<IReadOnlyList<Guid>> ExpireActiveListingsAsync(
        DateTime referenceUtc,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE listings
            SET status = 'expired',
                updated_at = @ReferenceUtc
            WHERE status = 'active'
              AND expires_at IS NOT NULL
              AND expires_at <= @ReferenceUtc
            RETURNING id;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(
            sql,
            new { ReferenceUtc = EnsureUtc(referenceUtc) },
            cancellationToken: cancellationToken);

        var ids = await connection.QueryAsync<Guid>(command);
        return ids.ToList();
    }

    public async Task<IReadOnlyList<JobRunRecord>> GetJobRunsAsync(
        JobRunQueryFilter filter,
        CancellationToken cancellationToken = default)
    {
        var sql = new StringBuilder("""
            SELECT
                id,
                job_name,
                status,
                started_at,
                finished_at,
                duration_ms,
                items_processed,
                error_message,
                metadata::text AS metadata,
                created_at
            FROM job_runs
            WHERE 1 = 1
            """);

        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(filter.JobName))
        {
            sql.AppendLine(" AND job_name = @JobName");
            parameters.Add("JobName", filter.JobName.Trim());
        }

        var clampedLimit = Math.Clamp(filter.Limit, 1, 200);
        sql.AppendLine(" ORDER BY started_at DESC, created_at DESC LIMIT @Limit;");
        parameters.Add("Limit", clampedLimit);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql.ToString(), parameters, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<JobRunRecord>(command);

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
}
