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

    public async Task<IngestionBatchResponse> IngestTextAsync(
        IReadOnlyList<string> messages,
        string? sourceName,
        CancellationToken cancellationToken = default)
    {
        var nonEmptyMessages = messages
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .ToList();

        var startedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var batchId = await _repository.CreateBatchAsync(
            sourceType: "whatsapp",
            sourceName: string.IsNullOrWhiteSpace(sourceName) ? "whatsapp-text" : sourceName.Trim(),
            totalItems: nonEmptyMessages.Count,
            startedAtUtc: startedAtUtc,
            cancellationToken: cancellationToken);

        var parsedItems = nonEmptyMessages
            .Select(message => _messageParser.Parse(message))
            .ToList();

        return await ProcessParsedItemsAsync(
            batchId: batchId,
            sourceType: "whatsapp",
            parsedItems: parsedItems,
            rawInputs: nonEmptyMessages,
            cancellationToken: cancellationToken);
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

        var rawItems = parseResult.Items
            .Select(item => item.Listing?.RawPayload ?? string.Empty)
            .ToList();

        return await ProcessParsedItemsAsync(
            batchId: batchId,
            sourceType: "xml",
            parsedItems: parseResult.Items,
            rawInputs: rawItems,
            cancellationToken: cancellationToken);
    }

    private async Task<IngestionBatchResponse> ProcessParsedItemsAsync(
        Guid batchId,
        string sourceType,
        IReadOnlyList<MessageParseResult> parsedItems,
        IReadOnlyList<string> rawInputs,
        CancellationToken cancellationToken)
    {
        var seenHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenExternalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var outcomes = new List<IngestionItemOutcome>(parsedItems.Count);
        var createdItems = 0;
        var duplicateItems = 0;
        var failedItems = 0;

        for (var i = 0; i < parsedItems.Count; i++)
        {
            var parseResult = parsedItems[i];
            var rawInput = i < rawInputs.Count ? rawInputs[i] : string.Empty;
            var snippet = TruncateSnippet(rawInput);

            if (!parseResult.IsValid || parseResult.Listing is null)
            {
                failedItems++;
                var failureMessage = parseResult.ErrorMessage
                    ?? "Anúncio ignorado por conter dados incompletos ou inválidos.";

                var errorDetails = JsonSerializer.Serialize(new
                {
                    itemIndex = i,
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
                    Index = i,
                    Status = "failed",
                    ContentHash = parseResult.Listing?.ContentHash,
                    Message = failureMessage
                });

                continue;
            }

            var parsed = parseResult.Listing;
            var isDuplicateByHash = !seenHashes.Add(parsed.ContentHash)
                || await _repository.ExistsByContentHashAsync(parsed.ContentHash, cancellationToken);

            var isDuplicateByExternalId = !string.IsNullOrWhiteSpace(parsed.ExternalId)
                && (!seenExternalIds.Add(parsed.ExternalId)
                    || await _repository.ExistsByExternalIdAsync(sourceType, parsed.ExternalId, cancellationToken));

            if (isDuplicateByHash || isDuplicateByExternalId)
            {
                duplicateItems++;
                var duplicateReason = isDuplicateByExternalId && !isDuplicateByHash
                    ? $"Anúncio duplicado ignorado (external_id já cadastrado: '{parsed.ExternalId}')."
                    : "Anúncio duplicado ignorado (content_hash já existente).";

                var dupDetails = JsonSerializer.Serialize(new
                {
                    itemIndex = i,
                    sourceType,
                    contentHash = parsed.ContentHash,
                    externalId = parsed.ExternalId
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
                    Index = i,
                    Status = "duplicate",
                    ContentHash = parsed.ContentHash,
                    Message = duplicateReason
                });

                continue;
            }

            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var listingRecord = new ListingRecord
            {
                ExternalId = parsed.ExternalId,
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
                ContactName = parsed.ContactName,
                ContactPhone = parsed.ContactPhone,
                Status = "active",
                RawPayload = parsed.RawPayload,
                ContentHash = parsed.ContentHash,
                PublishedAt = nowUtc,
                ExpiresAt = nowUtc.AddDays(DefaultExpirationDays),
                CreatedAt = nowUtc,
                UpdatedAt = nowUtc
            };

            var insertedId = await _repository.InsertListingAsync(listingRecord, cancellationToken);
            createdItems++;

            var successDetails = JsonSerializer.Serialize(new
            {
                itemIndex = i,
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
                Index = i,
                Status = "created",
                ListingId = insertedId,
                ContentHash = parsed.ContentHash,
                Message = "Anúncio importado com sucesso."
            });
        }

        var processedItems = createdItems + duplicateItems + failedItems;
        var errorSummary = failedItems > 0
            ? $"{failedItems} item(ns) falharam na validação durante a ingestão."
            : null;

        await _repository.CompleteBatchAsync(
            batchId: batchId,
            status: "completed",
            totalItems: parsedItems.Count,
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
            TotalItems = parsedItems.Count,
            ProcessedItems = processedItems,
            CreatedItems = createdItems,
            DuplicateItems = duplicateItems,
            FailedItems = failedItems,
            ErrorSummary = errorSummary,
            Items = outcomes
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
}
