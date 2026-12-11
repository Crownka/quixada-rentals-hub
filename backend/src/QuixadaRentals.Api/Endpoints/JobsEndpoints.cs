using QuixadaRentals.Api.Jobs;
using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Repositories;

namespace QuixadaRentals.Api.Endpoints;

public static class JobsEndpoints
{
    public static IEndpointRouteBuilder MapJobsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/jobs/expire-listings", TriggerExpireListingsAsync)
            .WithName("TriggerExpireListingsJob");

        endpoints.MapGet("/api/jobs/runs", GetJobRunsAsync)
            .WithName("GetJobRuns");

        return endpoints;
    }

    private static async Task<IResult> TriggerExpireListingsAsync(
        ListingExpirationService expirationService,
        CancellationToken cancellationToken)
    {
        try
        {
            var run = await expirationService.RunAsync("manual", cancellationToken);

            if (string.Equals(run.Status, "failed", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Json(
                    run,
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            return Results.Ok(run);
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                new { message = ex.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetJobRunsAsync(
        string? jobName,
        int? limit,
        IJobRepository jobRepository,
        CancellationToken cancellationToken)
    {
        if (limit.HasValue && limit.Value <= 0)
        {
            return Results.BadRequest(new
            {
                message = "O parâmetro 'limit' deve ser maior que zero."
            });
        }

        try
        {
            var filter = new JobRunQueryFilter
            {
                JobName = jobName,
                Limit = limit ?? 50
            };

            var items = await jobRepository.GetJobRunsAsync(filter, cancellationToken);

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
