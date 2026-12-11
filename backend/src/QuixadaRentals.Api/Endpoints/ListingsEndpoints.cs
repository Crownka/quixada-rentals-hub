using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Repositories;
using QuixadaRentals.Api.Xml;

namespace QuixadaRentals.Api.Endpoints;

public static class ListingsEndpoints
{
    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "active",
        "inactive",
        "expired",
        "archived"
    };

    public static IEndpointRouteBuilder MapListingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/listings", GetListingsAsync)
            .WithName("GetListings");

        endpoints.MapGet("/api/listings/feed.xml", GetListingsFeedXmlAsync)
            .WithName("GetListingsFeedXml");

        return endpoints;
    }

    private static async Task<IResult> GetListingsAsync(
        string? neighborhood,
        decimal? maxPrice,
        string? status,
        string? q,
        IIngestionRepository repository,
        CancellationToken cancellationToken)
    {
        if (maxPrice.HasValue && maxPrice.Value < 0)
        {
            return Results.BadRequest(new
            {
                message = "O parâmetro 'maxPrice' não pode ser negativo."
            });
        }

        if (q is not null && q.Length > ListingSearchSqlBuilder.MaxQueryLength)
        {
            return Results.BadRequest(new
            {
                message = $"O parâmetro 'q' não pode ter mais de {ListingSearchSqlBuilder.MaxQueryLength} caracteres."
            });
        }

        if (!string.IsNullOrWhiteSpace(status) && !AllowedStatuses.Contains(status.Trim()))
        {
            return Results.BadRequest(new
            {
                message = "Status inválido. Valores permitidos: active, inactive, expired, archived."
            });
        }

        try
        {
            var filter = new ListingQueryFilter
            {
                Neighborhood = neighborhood,
                MaxPrice = maxPrice,
                Status = status,
                Query = q
            };

            var items = await repository.GetListingsAsync(filter, cancellationToken);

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

    private static async Task<IResult> GetListingsFeedXmlAsync(
        IIngestionRepository repository,
        XmlFeedGenerator feedGenerator,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        try
        {
            var activeListings = await repository.GetActiveListingsAsync(cancellationToken);
            var xml = feedGenerator.Generate(activeListings, timeProvider.GetUtcNow());

            return Results.Content(xml, "application/xml; charset=utf-8");
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                new { message = ex.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
