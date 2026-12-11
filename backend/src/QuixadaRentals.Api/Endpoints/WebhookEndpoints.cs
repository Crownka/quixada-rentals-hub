using System.Text.Json;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Services;

namespace QuixadaRentals.Api.Endpoints;

public static class WebhookEndpoints
{
    public static IEndpointRouteBuilder MapWebhookEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/webhooks/whatsapp", ReceiveWhatsAppWebhookAsync)
            .WithName("WhatsAppWebhook");

        return endpoints;
    }

    private static async Task<IResult> ReceiveWhatsAppWebhookAsync(
        HttpRequest request,
        WhatsAppWebhookParser webhookParser,
        IngestionService ingestionService,
        CancellationToken cancellationToken)
    {
        string body;
        using (var reader = new StreamReader(request.Body))
        {
            body = await reader.ReadToEndAsync(cancellationToken);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return Results.BadRequest(new
            {
                message = "Corpo JSON inválido. Envie o payload do webhook (ex.: Evolution API 'messages.upsert')."
            });
        }

        WebhookParseResult parsed;
        using (document)
        {
            parsed = webhookParser.Parse(document.RootElement);
        }

        // Responde 200 mesmo quando ignora, para o coletor não ficar reenviando o evento.
        if (parsed.IsIgnored || parsed.Message is null)
        {
            return Results.Ok(new
            {
                status = "ignored",
                message = parsed.IgnoreReason ?? "Evento ignorado."
            });
        }

        var sourceLabel = parsed.GroupName ?? parsed.InstanceName;
        var sourceName = string.IsNullOrWhiteSpace(sourceLabel) ? "whatsapp-webhook" : $"webhook:{sourceLabel}";

        try
        {
            var result = await ingestionService.IngestMessagesAsync(
                [parsed.Message],
                sourceName,
                new MessageIngestionOptions
                {
                    // Conversa casual do grupo não deve criar lote nem log no banco a cada mensagem.
                    PersistWhenAllIgnored = false,
                    DefaultSourceName = "whatsapp-webhook"
                },
                cancellationToken);

            return Results.Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                new { message = ex.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
