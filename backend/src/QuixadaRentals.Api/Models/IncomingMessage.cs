namespace QuixadaRentals.Api.Models;

/// <summary>
/// Mensagem de WhatsApp normalizada, independentemente da origem
/// (texto colado, arquivo .txt exportado ou webhook de coletor automático).
/// </summary>
public sealed class IncomingMessage
{
    public string Text { get; init; } = string.Empty;

    /// <summary>Telefone do remetente já normalizado (DDD + número), quando conhecido.</summary>
    public string? SenderPhone { get; init; }

    public string? SenderName { get; init; }

    /// <summary>Id da mensagem na origem (usado para deduplicação por source_type + external_id).</summary>
    public string? ExternalId { get; init; }

    public string? GroupName { get; init; }

    /// <summary>Data/hora original da mensagem em UTC, quando conhecida.</summary>
    public DateTime? SentAtUtc { get; init; }
}
