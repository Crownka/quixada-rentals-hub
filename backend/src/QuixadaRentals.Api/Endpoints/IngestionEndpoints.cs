using System.Text;
using System.Text.Json;
using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Services;

namespace QuixadaRentals.Api.Endpoints;

public static class IngestionEndpoints
{
    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/ingest/text", IngestTextAsync)
            .WithName("IngestText");

        endpoints.MapPost("/api/ingest/xml", IngestXmlAsync)
            .WithName("IngestXml");

        return endpoints;
    }

    private static async Task<IResult> IngestTextAsync(
        HttpRequest request,
        IngestionService ingestionService,
        CancellationToken cancellationToken)
    {
        var messages = new List<string>();
        string? sourceName = null;

        if (IsJsonContentType(request.ContentType))
        {
            IngestTextRequest? payload;
            try
            {
                payload = await request.ReadFromJsonAsync<IngestTextRequest>(cancellationToken);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new
                {
                    message = "Corpo JSON inválido. Envie 'text' (string) ou 'messages' (array de strings)."
                });
            }

            if (payload is not null)
            {
                sourceName = payload.SourceName;

                if (payload.Messages is { Count: > 0 })
                {
                    messages.AddRange(payload.Messages.Where(m => !string.IsNullOrWhiteSpace(m)));
                }

                if (!string.IsNullOrWhiteSpace(payload.Text))
                {
                    messages.AddRange(ListingMessageParser.SplitMessages(payload.Text));
                }
            }
        }
        else
        {
            var rawBody = await ReadBodyAsStringAsync(request, cancellationToken);
            messages.AddRange(ListingMessageParser.SplitMessages(rawBody));
        }

        if (messages.Count == 0)
        {
            return Results.BadRequest(new
            {
                message = "Nenhuma mensagem válida foi enviada. Informe 'messages', 'text' ou um corpo text/plain."
            });
        }

        try
        {
            var result = await ingestionService.IngestTextAsync(messages, sourceName, cancellationToken);
            return Results.Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                new { message = ex.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> IngestXmlAsync(
        HttpRequest request,
        IngestionService ingestionService,
        CancellationToken cancellationToken)
    {
        string? rawXml;
        string? sourceName = null;

        if (IsJsonContentType(request.ContentType))
        {
            IngestXmlRequest? payload;
            try
            {
                payload = await request.ReadFromJsonAsync<IngestXmlRequest>(cancellationToken);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new
                {
                    message = "Corpo JSON inválido. Envie o conteúdo XML no campo 'xml' ou utilize Content-Type application/xml."
                });
            }

            rawXml = payload?.Xml;
            sourceName = payload?.SourceName;
        }
        else
        {
            rawXml = await ReadBodyAsStringAsync(request, cancellationToken);
        }

        try
        {
            var result = await ingestionService.IngestXmlAsync(rawXml, sourceName, cancellationToken);

            if (string.Equals(result.Status, "failed", StringComparison.OrdinalIgnoreCase))
            {
                return Results.BadRequest(result);
            }

            return Results.Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                new { message = ex.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static bool IsJsonContentType(string? contentType)
    {
        return !string.IsNullOrWhiteSpace(contentType)
            && contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string> ReadBodyAsStringAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
