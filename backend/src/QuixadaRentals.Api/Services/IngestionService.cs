using System.Text.Json;
using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Repositories;
using QuixadaRentals.Api.Xml;

namespace QuixadaRentals.Api.Services;

public sealed class IngestionService
{
    public const int DefaultExpirationDays = 30;
    private const int MaxSnippetLength = 300;
    private const int MaxContactNameLength = 120;

    private readonly IIngestionRepository _repository;
    private readonly ListingMessageParser _messageParser;
    private readonly XmlListingParser _xmlParser;
    private readonly TimeProvider _timeProvider;

    public IngestionService(
        IIngestionRepository repository,
        ListingMessageParser messageParser,
        XmlListingParser xmlParser,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(messageParser);
        ArgumentNullException.ThrowIfNull(xmlParser);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _repository = repository;
        _messageParser = messageParser;
        _xmlParser = xmlParser;
        _timeProvider = timeProvider;
    }

    public Task<IngestionBatchResponse> IngestTextAsync(
        IReadOnlyList<string> messages,
        string? sourceName,
        CancellationToken cancellationToken = default)
    {
        var incoming = messages
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => new IncomingMessage { Text = m.Trim() })
            .ToList();

        return IngestMessagesAsync(incoming, sourceName, options: null, cancellationToken);
    }

    /// <summary>
    /// Pipeline comum de mensagens de WhatsApp (texto colado, .txt exportado e webhook):
    /// filtra intenção, deduplica, persiste ofertas válidas e registra logs.
    /// Mensagens ignoradas (procura, conversa casual, antigas) NÃO geram log individual;
    /// apenas contadores e um único log de resumo ao final do lote.
    /// </summary>
    public async Task<IngestionBatchResponse> IngestMessagesAsync(
        IReadOnlyList<IncomingMessage> messages,
        string? sourceName,
        MessageIngestionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        options ??= new MessageIngestionOptions();

        var items = messages.Where(m => !string.IsNullOrWhiteSpace(m.Text)).ToList();
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var ignored = new IgnoredCounts { MaxAgeDays = options.MaxMessageAgeDays };
        var pending = new List<PendingItem>();

        for (var i = 0; i < items.Count; i++)
        {
            var message = items[i];

            if (options.MaxMessageAgeDays is int maxAgeDays
                && message.SentAtUtc is DateTime sentAtUtc
                && sentAtUtc < nowUtc.AddDays(-maxAgeDays))
            {
                ignored.TooOld++;
                continue;
            }

            var parseResult = _messageParser.Parse(message.Text, message.SenderPhone);

            if (parseResult.IsIgnored)
            {
                if (parseResult.Intent == MessageIntent.Seeking)
                {
                    ignored.Seeking++;
                }
                else
                {
                    ignored.Unknown++;
                }

                continue;
            }

            pending.Add(new PendingItem(
                Index: i,
                Parse: parseResult,
                RawInput: message.Text.Trim(),
                ExternalId: string.IsNullOrWhiteSpace(message.ExternalId) ? null : message.ExternalId.Trim(),
                ContactName: ResolveContactName(message),
                PublishedAtUtc: EnsureUtc(message.SentAtUtc)));
        }

        if (!options.PersistWhenAllIgnored && pending.Count == 0)
        {
            return new IngestionBatchResponse
            {
                BatchId = Guid.Empty,
                SourceType = "whatsapp",
                Status = "ignored",
                TotalItems = items.Count,
                ProcessedItems = ignored.Total,
                IgnoredItems = ignored.Total
            };
        }

        var batchId = await _repository.CreateBatchAsync(
            sourceType: "whatsapp",
            sourceName: string.IsNullOrWhiteSpace(sourceName) ? options.DefaultSourceName : sourceName.Trim(),
            totalItems: items.Count,
            startedAtUtc: nowUtc,
            cancellationToken: cancellationToken);

        return await ProcessPendingAsync(
            batchId,
            "whatsapp",
            pending,
            items.Count,
            ignored,
            cancellationToken);
    }

    public async Task<IngestionBatchResponse> IngestXmlAsync(
        string? rawXml,
        string? sourceName,
        CancellationToken cancellationToken = default)
    {
        var startedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var parseResult = _xmlParser.Parse(rawXml);

        var batchId = await _repository.CreateBatchAsync(
            sourceType: "xml",
            sourceName: string.IsNullOrWhiteSpace(sourceName) ? "xml-upload" : sourceName.Trim(),
            totalItems: parseResult.Items.Count,
            startedAtUtc: startedAtUtc,
            cancellationToken: cancellationToken);

        if (!parseResult.IsDocumentValid)
        {
            var errorMessage = parseResult.DocumentError ?? "O XML enviado é inválido ou está malformado.";
            var detailsJson = JsonSerializer.Serialize(new
            {
                stage = "xml_document_validation",
                error = errorMessage
            });

            await _repository.InsertLogAsync(
                batchId: batchId,
                listingId: null,
                level: "error",
                message: errorMessage,
                rawSnippet: TruncateSnippet(rawXml),
                detailsJson: detailsJson,
                cancellationToken: cancellationToken);

            await _repository.CompleteBatchAsync(
                batchId: batchId,
                status: "failed",
                totalItems: 0,
                processedItems: 0,
                createdItems: 0,
                updatedItems: 0,
                failedItems: 1,
                errorSummary: errorMessage,
                finishedAtUtc: _timeProvider.GetUtcNow().UtcDateTime,
                cancellationToken: cancellationToken);

            return new IngestionBatchResponse
            {
                BatchId = batchId,
                SourceType = "xml",
                Status = "failed",
                TotalItems = 0,
                ProcessedItems = 0,
                CreatedItems = 0,
                DuplicateItems = 0,
                FailedItems = 1,
                ErrorSummary = errorMessage
            };
        }

        var pending = parseResult.Items
            .Select((item, index) => new PendingItem(
                Index: index,
                Parse: item,
                RawInput: item.Listing?.RawPayload ?? string.Empty,
                ExternalId: null,
                ContactName: null,
                PublishedAtUtc: null))
            .ToList();

        return await ProcessPendingAsync(
            batchId,
            "xml",
            pending,
            parseResult.Items.Count,
            new IgnoredCounts(),
            cancellationToken);
    }

    private async Task<IngestionBatchResponse> ProcessPendingAsync(
        Guid batchId,
        string sourceType,
        IReadOnlyList<PendingItem> pending,
        int totalItems,
        IgnoredCounts ignored,
        CancellationToken cancellationToken)
    {
        var seenHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenExternalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var outcomes = new List<IngestionItemOutcome>(pending.Count);
        var createdItems = 0;
        var duplicateItems = 0;
        var failedItems = 0;

        foreach (var item in pending)
        {
            var parseResult = item.Parse;
            var snippet = TruncateSnippet(item.RawInput);

            if (!parseResult.IsValid || parseResult.Listing is null)
            {
                failedItems++;
                var failureMessage = parseResult.ErrorMessage
                    ?? "Anúncio ignorado por conter dados incompletos ou inválidos.";

                var errorDetails = JsonSerializer.Serialize(new
                {
                    itemIndex = item.Index,
                    sourceType,
                    errors = parseResult.Errors
                });

                await _repository.InsertLogAsync(
                    batchId: batchId,
                    listingId: null,
                    level: "error",
                    message: failureMessage,
                    rawSnippet: snippet,
                    detailsJson: errorDetails,
                    cancellationToken: cancellationToken);

                outcomes.Add(new IngestionItemOutcome
                {
                    Index = item.Index,
                    Status = "failed",
                    ContentHash = parseResult.Listing?.ContentHash,
                    Message = failureMessage
                });

                continue;
            }

            var parsed = parseResult.Listing;
            var externalId = item.ExternalId ?? parsed.ExternalId;

            var isDuplicateByHash = !seenHashes.Add(parsed.ContentHash)
                || await _repository.ExistsByContentHashAsync(parsed.ContentHash, cancellationToken);

            var isDuplicateByExternalId = !string.IsNullOrWhiteSpace(externalId)
                && (!seenExternalIds.Add(externalId)
                    || await _repository.ExistsByExternalIdAsync(sourceType, externalId, cancellationToken));

            if (isDuplicateByHash || isDuplicateByExternalId)
            {
                duplicateItems++;
                var duplicateReason = isDuplicateByExternalId && !isDuplicateByHash
                    ? $"Anúncio duplicado ignorado (external_id já cadastrado: '{externalId}')."
                    : "Anúncio duplicado ignorado (content_hash já existente).";

                var dupDetails = JsonSerializer.Serialize(new
                {
                    itemIndex = item.Index,
                    sourceType,
                    contentHash = parsed.ContentHash,
                    externalId
                });

                await _repository.InsertLogAsync(
                    batchId: batchId,
                    listingId: null,
                    level: "warning",
                    message: duplicateReason,
                    rawSnippet: snippet,
                    detailsJson: dupDetails,
                    cancellationToken: cancellationToken);

                outcomes.Add(new IngestionItemOutcome
                {
                    Index = item.Index,
                    Status = "duplicate",
                    ContentHash = parsed.ContentHash,
                    Message = duplicateReason
                });

                continue;
            }

            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var listingRecord = new ListingRecord
            {
                ExternalId = externalId,
                SourceType = sourceType,
                BatchId = batchId,
                Title = parsed.Title,
                Description = parsed.Description,
                PropertyType = parsed.PropertyType,
                Neighborhood = parsed.Neighborhood,
                Address = parsed.Address,
                PriceMonthly = parsed.PriceMonthly,
                CondoFee = parsed.CondoFee,
                Bedrooms = parsed.Bedrooms,
                Bathrooms = parsed.Bathrooms,
                ParkingSpaces = parsed.ParkingSpaces,
                AreaSqm = parsed.AreaSqm,
                Furnished = parsed.Furnished,
                ContactName = parsed.ContactName ?? item.ContactName,
                ContactPhone = parsed.ContactPhone,
                Status = "active",
                RawPayload = parsed.RawPayload,
                ContentHash = parsed.ContentHash,
                PublishedAt = item.PublishedAtUtc ?? nowUtc,
                ExpiresAt = nowUtc.AddDays(DefaultExpirationDays),
                CreatedAt = nowUtc,
                UpdatedAt = nowUtc
            };

            var insertedId = await _repository.InsertListingAsync(listingRecord, cancellationToken);
            createdItems++;

            var successDetails = JsonSerializer.Serialize(new
            {
                itemIndex = item.Index,
                sourceType,
                neighborhood = listingRecord.Neighborhood,
                priceMonthly = listingRecord.PriceMonthly,
                expiresAtUtc = listingRecord.ExpiresAt
            });

            await _repository.InsertLogAsync(
                batchId: batchId,
                listingId: insertedId,
                level: "info",
                message: "Anúncio importado com sucesso.",
                rawSnippet: snippet,
                detailsJson: successDetails,
                cancellationToken: cancellationToken);

            outcomes.Add(new IngestionItemOutcome
            {
                Index = item.Index,
                Status = "created",
                ListingId = insertedId,
                ContentHash = parsed.ContentHash,
                Message = "Anúncio importado com sucesso."
            });
        }

        if (ignored.Total > 0)
        {
            await InsertIgnoredSummaryLogAsync(batchId, sourceType, ignored, cancellationToken);
        }

        var processedItems = createdItems + duplicateItems + failedItems + ignored.Total;
        var errorSummary = failedItems > 0
            ? $"{failedItems} item(ns) falharam na validação durante a ingestão."
            : null;

        await _repository.CompleteBatchAsync(
            batchId: batchId,
            status: "completed",
            totalItems: totalItems,
            processedItems: processedItems,
            createdItems: createdItems,
            updatedItems: 0,
            failedItems: failedItems,
            errorSummary: errorSummary,
            finishedAtUtc: _timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken: cancellationToken);

        return new IngestionBatchResponse
        {
            BatchId = batchId,
            SourceType = sourceType,
            Status = "completed",
            TotalItems = totalItems,
            ProcessedItems = processedItems,
            CreatedItems = createdItems,
            DuplicateItems = duplicateItems,
            FailedItems = failedItems,
            IgnoredItems = ignored.Total,
            ErrorSummary = errorSummary,
            Items = outcomes
        };
    }

    private async Task InsertIgnoredSummaryLogAsync(
        Guid batchId,
        string sourceType,
        IgnoredCounts ignored,
        CancellationToken cancellationToken)
    {
        var parts = new List<string>();

        if (ignored.Seeking > 0)
        {
            parts.Add($"{ignored.Seeking} de procura de imóvel");
        }

        if (ignored.Unknown > 0)
        {
            parts.Add($"{ignored.Unknown} sem indício de oferta de aluguel");
        }

        if (ignored.TooOld > 0)
        {
            parts.Add(ignored.MaxAgeDays.HasValue
                ? $"{ignored.TooOld} com mais de {ignored.MaxAgeDays} dias"
                : $"{ignored.TooOld} antigas");
        }

        var message =
            $"{ignored.Total} mensagem(ns) ignorada(s) por não serem ofertas de aluguel: {string.Join(", ", parts)}.";

        var details = JsonSerializer.Serialize(new
        {
            sourceType,
            ignoredTotal = ignored.Total,
            seeking = ignored.Seeking,
            unknown = ignored.Unknown,
            tooOld = ignored.TooOld,
            maxAgeDays = ignored.MaxAgeDays
        });

        await _repository.InsertLogAsync(
            batchId: batchId,
            listingId: null,
            level: "info",
            message: message,
            rawSnippet: null,
            detailsJson: details,
            cancellationToken: cancellationToken);
    }

    private static string? ResolveContactName(IncomingMessage message)
    {
        var name = message.SenderName?.Trim();
        if (string.IsNullOrEmpty(name) || !name.Any(char.IsLetter))
        {
            return null;
        }

        return name.Length <= MaxContactNameLength ? name : name[..MaxContactNameLength];
    }

    private static DateTime? EnsureUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static string? TruncateSnippet(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var trimmed = input.Trim();
        return trimmed.Length <= MaxSnippetLength
            ? trimmed
            : trimmed[..MaxSnippetLength] + "...";
    }

    private sealed record PendingItem(
        int Index,
        MessageParseResult Parse,
        string RawInput,
        string? ExternalId,
        string? ContactName,
        DateTime? PublishedAtUtc);
}
