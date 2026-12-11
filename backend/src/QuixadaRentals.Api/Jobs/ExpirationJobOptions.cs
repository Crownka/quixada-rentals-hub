namespace QuixadaRentals.Api.Jobs;

public sealed class ExpirationJobOptions
{
    public const string SectionName = "ExpirationJob";

    public bool Enabled { get; set; }

    public double IntervalHours { get; set; } = 6;

    public bool RunOnStartup { get; set; }
}
