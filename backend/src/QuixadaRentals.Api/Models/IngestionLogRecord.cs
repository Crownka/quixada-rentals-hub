namespace QuixadaRentals.Api.Models;

public sealed class IngestionLogRecord
{
    public long Id { get; set; }

    public Guid BatchId { get; set; }

    public Guid? ListingId { get; set; }

    public string Level { get; set; } = "info";

    public string Message { get; set; } = string.Empty;

    public string? RawSnippet { get; set; }

    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; }
}
