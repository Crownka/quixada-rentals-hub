namespace QuixadaRentals.Api.Models;

public sealed class IngestTextRequest
{
    public string? Text { get; set; }

    public List<string>? Messages { get; set; }

    public string? SourceName { get; set; }
}

public sealed class IngestXmlRequest
{
    public string? Xml { get; set; }

    public string? SourceName { get; set; }
}

public sealed class IngestionItemOutcome
{
    public int Index { get; set; }

    public string Status { get; set; } = string.Empty;

    public Guid? ListingId { get; set; }

    public string? ContentHash { get; set; }

    public string Message { get; set; } = string.Empty;
}

public sealed class IngestionBatchResponse
{
    public Guid BatchId { get; set; }

    public string SourceType { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public int TotalItems { get; set; }

    public int ProcessedItems { get; set; }

    public int CreatedItems { get; set; }

    public int DuplicateItems { get; set; }

    public int FailedItems { get; set; }

    public int IgnoredItems { get; set; }

    public string? ErrorSummary { get; set; }

    public List<IngestionItemOutcome> Items { get; set; } = [];
}

public sealed class ListingQueryFilter
{
    public string? Neighborhood { get; set; }

    public decimal? MaxPrice { get; set; }

    public string? Query { get; set; }

    public string? Status { get; set; }
}

public sealed class IngestionLogQueryFilter
{
    public string? Level { get; set; }

    public Guid? BatchId { get; set; }

    public int Limit { get; set; } = 50;
}
