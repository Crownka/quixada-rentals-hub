using System.Text.Json;
using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Repositories;

namespace QuixadaRentals.Api.Jobs;

public sealed class ListingExpirationService
{
    public const string JobName = "expire_listings";

    private readonly IJobRepository _jobRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ListingExpirationService> _logger;

    public ListingExpirationService(
        IJobRepository jobRepository,
        TimeProvider timeProvider,
        ILogger<ListingExpirationService> logger)
    {
        ArgumentNullException.ThrowIfNull(jobRepository);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _jobRepository = jobRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<JobRunRecord> RunAsync(
        string trigger = "manual",
        CancellationToken cancellationToken = default)
    {
        var normalizedTrigger = string.IsNullOrWhiteSpace(trigger) ? "manual" : trigger.Trim().ToLowerInvariant();
        var startedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var startTimestamp = _timeProvider.GetTimestamp();

        var initialMetadata = JsonSerializer.Serialize(new
        {
            trigger = normalizedTrigger,
            referenceUtc = startedAtUtc
        });

        var jobRunId = await _jobRepository.CreateJobRunAsync(
            JobName,
            startedAtUtc,
            initialMetadata,
            cancellationToken);

        try
        {
            var expiredIds = await _jobRepository.ExpireActiveListingsAsync(startedAtUtc, cancellationToken);
            var finishedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var durationMs = CalculateDurationMs(startTimestamp);

            var successMetadata = JsonSerializer.Serialize(new
            {
                trigger = normalizedTrigger,
                referenceUtc = startedAtUtc,
                expiredCount = expiredIds.Count
            });

            await _jobRepository.CompleteJobRunAsync(
                jobRunId: jobRunId,
                status: "succeeded",
                finishedAtUtc: finishedAtUtc,
                durationMs: durationMs,
                itemsProcessed: expiredIds.Count,
                errorMessage: null,
                metadataJson: successMetadata,
                cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Rotina {JobName} ({Trigger}) concluída com sucesso: {Count} anúncio(s) expirado(s) em {DurationMs} ms.",
                JobName,
                normalizedTrigger,
                expiredIds.Count,
                durationMs);

            return new JobRunRecord
            {
                Id = jobRunId,
                JobName = JobName,
                Status = "succeeded",
                StartedAt = startedAtUtc,
                FinishedAt = finishedAtUtc,
                DurationMs = durationMs,
                ItemsProcessed = expiredIds.Count,
                ErrorMessage = null,
                Metadata = successMetadata,
                CreatedAt = startedAtUtc
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var finishedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var durationMs = CalculateDurationMs(startTimestamp);
            var errorMessage = $"Falha ao executar a rotina de expiração de anúncios: {ex.Message}";

            var failureMetadata = JsonSerializer.Serialize(new
            {
                trigger = normalizedTrigger,
                referenceUtc = startedAtUtc,
                exceptionType = ex.GetType().Name
            });

            _logger.LogError(
                ex,
                "Erro na rotina {JobName} ({Trigger}) após {DurationMs} ms.",
                JobName,
                normalizedTrigger,
                durationMs);

            try
            {
                await _jobRepository.CompleteJobRunAsync(
                    jobRunId: jobRunId,
                    status: "failed",
                    finishedAtUtc: finishedAtUtc,
                    durationMs: durationMs,
                    itemsProcessed: 0,
                    errorMessage: errorMessage,
                    metadataJson: failureMetadata,
                    cancellationToken: CancellationToken.None);
            }
            catch (Exception persistEx)
            {
                _logger.LogError(
                    persistEx,
                    "Não foi possível atualizar o registro de falha {JobRunId} em job_runs.",
                    jobRunId);
            }

            return new JobRunRecord
            {
                Id = jobRunId,
                JobName = JobName,
                Status = "failed",
                StartedAt = startedAtUtc,
                FinishedAt = finishedAtUtc,
                DurationMs = durationMs,
                ItemsProcessed = 0,
                ErrorMessage = errorMessage,
                Metadata = failureMetadata,
                CreatedAt = startedAtUtc
            };
        }
    }

    private int CalculateDurationMs(long startTimestamp)
    {
        var elapsed = _timeProvider.GetElapsedTime(startTimestamp);
        return (int)Math.Clamp(Math.Round(elapsed.TotalMilliseconds), 0, int.MaxValue);
    }
}
