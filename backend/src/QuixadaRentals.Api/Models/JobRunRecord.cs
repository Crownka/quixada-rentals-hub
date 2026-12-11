namespace QuixadaRentals.Api.Models;

public sealed class JobRunRecord
{
    public Guid Id { get; set; }

    public string JobName { get; set; } = string.Empty;

    public string Status { get; set; } = "running";

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public int? DurationMs { get; set; }

    public int ItemsProcessed { get; set; }

    public string? ErrorMessage { get; set; }

    public string? Metadata { get; set; }

    public DateTime CreatedAt { get; set; }
}

public sealed class JobRunQueryFilter
{
    public string? JobName { get; set; }

    public int Limit { get; set; } = 50;
}
