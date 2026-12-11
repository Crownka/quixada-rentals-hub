using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QuixadaRentals.Api.Jobs;
using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Repositories;

namespace QuixadaRentals.Tests;

public class ListingExpirationServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 11, 0, 20, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunAsync_DeveExpirarApenasAnunciosAtivosVencidosEPreservarValidos()
    {
        var repository = new InMemoryJobRepository();
        var originalUpdatedAt = FixedUtcNow.UtcDateTime.AddDays(-5);

        var vencidoPassado = new ListingRecord
        {
            Id = Guid.NewGuid(),
            Title = "Kitnet vencida há 2 dias",
            Status = "active",
            ExpiresAt = FixedUtcNow.UtcDateTime.AddDays(-2),
            UpdatedAt = originalUpdatedAt
        };
        var vencidoNoLimite = new ListingRecord
        {
            Id = Guid.NewGuid(),
            Title = "Casa vencendo exatamente agora",
            Status = "active",
            ExpiresAt = FixedUtcNow.UtcDateTime,
            UpdatedAt = originalUpdatedAt
        };
        var aindaValido = new ListingRecord
        {
            Id = Guid.NewGuid(),
            Title = "Apartamento válido por mais 10 dias",
            Status = "active",
            ExpiresAt = FixedUtcNow.UtcDateTime.AddDays(10),
            UpdatedAt = originalUpdatedAt
        };
        var semDataExpiracao = new ListingRecord
        {
            Id = Guid.NewGuid(),
            Title = "Casa sem data de expiração",
            Status = "active",
            ExpiresAt = null,
            UpdatedAt = originalUpdatedAt
        };
        var jaInativo = new ListingRecord
        {
            Id = Guid.NewGuid(),
            Title = "Anúncio já inativo",
            Status = "inactive",
            ExpiresAt = FixedUtcNow.UtcDateTime.AddDays(-10),
            UpdatedAt = originalUpdatedAt
        };

        repository.Listings.AddRange([vencidoPassado, vencidoNoLimite, aindaValido, semDataExpiracao, jaInativo]);

        var service = CreateService(repository);

        var result = await service.RunAsync("manual");

        Assert.Equal("expired", vencidoPassado.Status);
        Assert.Equal(FixedUtcNow.UtcDateTime, vencidoPassado.UpdatedAt);

        Assert.Equal("expired", vencidoNoLimite.Status);
        Assert.Equal(FixedUtcNow.UtcDateTime, vencidoNoLimite.UpdatedAt);

        Assert.Equal("active", aindaValido.Status);
        Assert.Equal(originalUpdatedAt, aindaValido.UpdatedAt);

        Assert.Equal("active", semDataExpiracao.Status);
        Assert.Equal(originalUpdatedAt, semDataExpiracao.UpdatedAt);

        Assert.Equal("inactive", jaInativo.Status);
        Assert.Equal(originalUpdatedAt, jaInativo.UpdatedAt);

        Assert.Equal(ListingExpirationService.JobName, result.JobName);
        Assert.Equal("succeeded", result.Status);
        Assert.Equal(2, result.ItemsProcessed);
        Assert.Null(result.ErrorMessage);
        Assert.Equal(DateTimeKind.Utc, result.StartedAt.Kind);
        Assert.NotNull(result.FinishedAt);
        Assert.Equal(DateTimeKind.Utc, result.FinishedAt!.Value.Kind);
        Assert.NotNull(result.DurationMs);
        Assert.True(result.DurationMs >= 0);

        var persistedRun = Assert.Single(repository.JobRuns);
        Assert.Equal("succeeded", persistedRun.Status);
        Assert.Equal(2, persistedRun.ItemsProcessed);

        using var metadataDoc = JsonDocument.Parse(persistedRun.Metadata!);
        Assert.Equal("manual", metadataDoc.RootElement.GetProperty("trigger").GetString());
        Assert.Equal(2, metadataDoc.RootElement.GetProperty("expiredCount").GetInt32());
    }

    [Fact]
    public async Task RunAsync_DeveRegistrarSucessoComZeroItensQuandoTodosEstiveremValidos()
    {
        var repository = new InMemoryJobRepository();
        repository.Listings.Add(new ListingRecord
        {
            Id = Guid.NewGuid(),
            Title = "Kitnet válida",
            Status = "active",
            ExpiresAt = FixedUtcNow.UtcDateTime.AddDays(15),
            UpdatedAt = FixedUtcNow.UtcDateTime.AddDays(-1)
        });

        var service = CreateService(repository);

        var result = await service.RunAsync("scheduled");

        Assert.Equal("succeeded", result.Status);
        Assert.Equal(0, result.ItemsProcessed);
        Assert.Equal("active", repository.Listings[0].Status);

        var persistedRun = Assert.Single(repository.JobRuns);
        Assert.Equal("succeeded", persistedRun.Status);
        Assert.Equal(0, persistedRun.ItemsProcessed);
    }

    [Fact]
    public async Task RunAsync_DeveRegistrarFalhaEmJobRunsQuandoOcorrerErroNaExpiracao()
    {
        var repository = new InMemoryJobRepository
        {
            ExceptionOnExpire = new TimeoutException("Tempo limite simulado no banco Neon.")
        };

        var service = CreateService(repository);

        var result = await service.RunAsync("manual");

        Assert.Equal("failed", result.Status);
        Assert.Equal(0, result.ItemsProcessed);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("Falha ao executar a rotina de expiração", result.ErrorMessage);
        Assert.Contains("Tempo limite simulado", result.ErrorMessage);

        var persistedRun = Assert.Single(repository.JobRuns);
        Assert.Equal("failed", persistedRun.Status);
        Assert.Equal(0, persistedRun.ItemsProcessed);
        Assert.Equal(result.ErrorMessage, persistedRun.ErrorMessage);

        using var metadataDoc = JsonDocument.Parse(persistedRun.Metadata!);
        Assert.Equal("TimeoutException", metadataDoc.RootElement.GetProperty("exceptionType").GetString());
    }

    [Fact]
    public async Task BackgroundService_NaoDeveCriarEscopoNemTocarNoBancoQuandoDesabilitado()
    {
        var scopeFactory = new TrackingScopeFactory();
        var options = Options.Create(new ExpirationJobOptions
        {
            Enabled = false,
            IntervalHours = 6,
            RunOnStartup = true
        });

        var worker = new ListingExpirationBackgroundService(
            scopeFactory,
            options,
            NullLogger<ListingExpirationBackgroundService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(0, scopeFactory.CreatedScopes);
    }

    private static ListingExpirationService CreateService(InMemoryJobRepository repository)
    {
        return new ListingExpirationService(
            repository,
            new FixedTimeProvider(FixedUtcNow),
            NullLogger<ListingExpirationService>.Instance);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class TrackingScopeFactory : IServiceScopeFactory
    {
        public int CreatedScopes { get; private set; }

        public IServiceScope CreateScope()
        {
            CreatedScopes++;
            throw new InvalidOperationException("Não deveria criar escopo quando o job está desabilitado.");
        }
    }

    private sealed class InMemoryJobRepository : IJobRepository
    {
        public List<ListingRecord> Listings { get; } = [];
        public List<JobRunRecord> JobRuns { get; } = [];
        public Exception? ExceptionOnExpire { get; set; }

        public Task<Guid> CreateJobRunAsync(
            string jobName,
            DateTime startedAtUtc,
            string? metadataJson,
            CancellationToken cancellationToken = default)
        {
            var id = Guid.NewGuid();
            JobRuns.Add(new JobRunRecord
            {
                Id = id,
                JobName = jobName,
                Status = "running",
                StartedAt = startedAtUtc,
                Metadata = metadataJson,
                CreatedAt = startedAtUtc
            });

            return Task.FromResult(id);
        }

        public Task CompleteJobRunAsync(
            Guid jobRunId,
            string status,
            DateTime finishedAtUtc,
            int durationMs,
            int itemsProcessed,
            string? errorMessage,
            string? metadataJson,
            CancellationToken cancellationToken = default)
        {
            var run = JobRuns.Single(r => r.Id == jobRunId);
            run.Status = status;
            run.FinishedAt = finishedAtUtc;
            run.DurationMs = durationMs;
            run.ItemsProcessed = itemsProcessed;
            run.ErrorMessage = errorMessage;
            run.Metadata = metadataJson;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Guid>> ExpireActiveListingsAsync(
            DateTime referenceUtc,
            CancellationToken cancellationToken = default)
        {
            if (ExceptionOnExpire is not null)
            {
                throw ExceptionOnExpire;
            }

            var expiredIds = new List<Guid>();
            foreach (var listing in Listings)
            {
                if (string.Equals(listing.Status, "active", StringComparison.OrdinalIgnoreCase)
                    && listing.ExpiresAt.HasValue
                    && listing.ExpiresAt.Value <= referenceUtc)
                {
                    listing.Status = "expired";
                    listing.UpdatedAt = referenceUtc;
                    expiredIds.Add(listing.Id);
                }
            }

            return Task.FromResult<IReadOnlyList<Guid>>(expiredIds);
        }

        public Task<IReadOnlyList<JobRunRecord>> GetJobRunsAsync(
            JobRunQueryFilter filter,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<JobRunRecord> query = JobRuns;

            if (!string.IsNullOrWhiteSpace(filter.JobName))
            {
                query = query.Where(r =>
                    string.Equals(r.JobName, filter.JobName, StringComparison.OrdinalIgnoreCase));
            }

            return Task.FromResult<IReadOnlyList<JobRunRecord>>(
                query.OrderByDescending(r => r.StartedAt).Take(filter.Limit).ToList());
        }
    }
}
