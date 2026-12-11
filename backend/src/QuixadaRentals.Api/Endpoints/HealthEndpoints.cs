using System.Diagnostics;
using Dapper;
using QuixadaRentals.Api.Database;

namespace QuixadaRentals.Api.Endpoints;

public static class HealthEndpoints
{
    private const int HealthCheckTimeoutSeconds = 5;

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/health", CheckHealthAsync)
            .WithName("GetHealth");

        return endpoints;
    }

    private static async Task<IResult> CheckHealthAsync(
        IDbConnectionFactory connectionFactory,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("HealthCheck");
        var checkedAtUtc = DateTimeOffset.UtcNow;

        if (!connectionFactory.IsConfigured)
        {
            return Results.Json(
                new
                {
                    status = "unhealthy",
                    message = connectionFactory.ConfigurationError
                        ?? "A conexão com o banco de dados não foi configurada.",
                    database = new
                    {
                        status = "not_configured"
                    },
                    checkedAtUtc
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(HealthCheckTimeoutSeconds));

        var stopwatch = Stopwatch.StartNew();

        try
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(timeoutCts.Token);
            var command = new CommandDefinition(
                "SELECT 1 AS Ok, NOW() AS ServerTimeUtc",
                commandTimeout: HealthCheckTimeoutSeconds,
                cancellationToken: timeoutCts.Token);

            var result = await connection.QuerySingleAsync<DatabaseHealthResult>(command);
            var serverTimeUtc = NormalizeToUtc(result.ServerTimeUtc);
            stopwatch.Stop();

            return Results.Ok(new
            {
                status = "healthy",
                message = "API operacional e conexão com o PostgreSQL verificada com sucesso.",
                database = new
                {
                    status = result.Ok == 1 ? "connected" : "unexpected_response",
                    latencyMs = stopwatch.ElapsedMilliseconds,
                    serverTimeUtc
                },
                checkedAtUtc
            });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();
            logger.LogError(
                "Tempo limite excedido ao verificar conexão com o banco de dados ({LatencyMs} ms).",
                stopwatch.ElapsedMilliseconds);

            return Results.Json(
                new
                {
                    status = "unhealthy",
                    message = "Tempo limite excedido ao conectar ao banco de dados PostgreSQL.",
                    database = new
                    {
                        status = "timeout",
                        latencyMs = stopwatch.ElapsedMilliseconds
                    },
                    checkedAtUtc
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(
                ex,
                "Falha ao verificar a conexão com o banco de dados PostgreSQL ({LatencyMs} ms).",
                stopwatch.ElapsedMilliseconds);

            return Results.Json(
                new
                {
                    status = "unhealthy",
                    message = "Não foi possível conectar ao banco de dados PostgreSQL. Verifique a string de conexão, o SSL e a disponibilidade do servidor Neon.",
                    database = new
                    {
                        status = "disconnected",
                        latencyMs = stopwatch.ElapsedMilliseconds
                    },
                    checkedAtUtc
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static DateTimeOffset NormalizeToUtc(DateTime value)
    {
        var utcDateTime = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return new DateTimeOffset(utcDateTime, TimeSpan.Zero);
    }

    private sealed class DatabaseHealthResult
    {
        public int Ok { get; init; }

        public DateTime ServerTimeUtc { get; init; }
    }
}
