namespace QuixadaRentals.Api.Models;

public sealed class IngestionBatchRecord
{
    public Guid Id { get; set; }

    public string SourceType { get; set; } = string.Empty;

    public string? SourceName { get; set; }

    public string Status { get; set; } = "pending";

    public int TotalItems { get; set; }

    public int ProcessedItems { get; set; }

    public int CreatedItems { get; set; }

    public int UpdatedItems { get; set; }

    public int FailedItems { get; set; }

    public string? ErrorSummary { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public DateTime CreatedAt { get; set; }
}
