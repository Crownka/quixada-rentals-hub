namespace QuixadaRentals.Api.Parsing;

public sealed class ParsedListingData
{
    public string? ExternalId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? PropertyType { get; init; }

    public string? Neighborhood { get; init; }

    public string? Address { get; init; }

    public decimal? PriceMonthly { get; init; }

    public decimal? CondoFee { get; init; }

    public short? Bedrooms { get; init; }

    public short? Bathrooms { get; init; }

    public short? ParkingSpaces { get; init; }

    public decimal? AreaSqm { get; init; }

    public bool? Furnished { get; init; }

    public string? ContactName { get; init; }

    public string? ContactPhone { get; init; }

    public string ContentHash { get; init; } = string.Empty;

    public string RawPayload { get; init; } = string.Empty;
}

/// <summary>
/// Intenção identificada em uma mensagem de grupo de WhatsApp.
/// </summary>
public enum MessageIntent
{
    /// <summary>Oferta real de aluguel (ou item vindo de XML).</summary>
    Offer,

    /// <summary>Pessoa procurando imóvel (não deve virar anúncio).</summary>
    Seeking,

    /// <summary>Conversa casual, venda ou assunto sem indício de oferta de aluguel.</summary>
    Unknown
}

public sealed class MessageParseResult
{
    public bool IsValid { get; init; }

    public MessageIntent Intent { get; init; } = MessageIntent.Offer;

    public bool IsIgnored => Intent != MessageIntent.Offer;

    public string? IgnoreReason { get; init; }

    public ParsedListingData? Listing { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = [];

    public string? ErrorMessage => Errors.Count == 0 ? null : string.Join(" ", Errors);
}
