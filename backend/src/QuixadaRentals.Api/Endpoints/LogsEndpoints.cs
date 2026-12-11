using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Repositories;

namespace QuixadaRentals.Api.Endpoints;

public static class LogsEndpoints
{
    private static readonly HashSet<string> AllowedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "debug",
        "info",
        "warning",
        "error"
    };

    public static IEndpointRouteBuilder MapLogsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/logs", GetLogsAsync)
            .WithName("GetIngestionLogs");

        return endpoints;
    }

    private static async Task<IResult> GetLogsAsync(
        string? level,
        Guid? batchId,
        int? limit,
        IIngestionRepository repository,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(level) && !AllowedLevels.Contains(level.Trim()))
        {
            return Results.BadRequest(new
            {
                message = "Nível de log inválido. Valores permitidos: debug, info, warning, error."
            });
        }

        if (limit.HasValue && limit.Value <= 0)
        {
            return Results.BadRequest(new
            {
                message = "O parâmetro 'limit' deve ser maior que zero."
            });
        }

        try
        {
            var filter = new IngestionLogQueryFilter
            {
                Level = level,
                BatchId = batchId,
                Limit = limit ?? 50
            };

            var items = await repository.GetLogsAsync(filter, cancellationToken);

            return Results.Ok(new
            {
                total = items.Count,
                items
            });
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                new { message = ex.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
