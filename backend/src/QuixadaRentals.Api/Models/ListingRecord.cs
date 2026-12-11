namespace QuixadaRentals.Api.Models;

public sealed class ListingRecord
{
    public Guid Id { get; set; }

    public string? ExternalId { get; set; }

    public string SourceType { get; set; } = string.Empty;

    public Guid? BatchId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? PropertyType { get; set; }

    public string? Neighborhood { get; set; }

    public string? Address { get; set; }

    public decimal? PriceMonthly { get; set; }

    public decimal? CondoFee { get; set; }

    public short? Bedrooms { get; set; }

    public short? Bathrooms { get; set; }

    public short? ParkingSpaces { get; set; }

    public decimal? AreaSqm { get; set; }

    public bool? Furnished { get; set; }

    public string? ContactName { get; set; }

    public string? ContactPhone { get; set; }

    public string Status { get; set; } = "active";

    public string? RawPayload { get; set; }

    public string? ContentHash { get; set; }

    public DateTime? PublishedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
