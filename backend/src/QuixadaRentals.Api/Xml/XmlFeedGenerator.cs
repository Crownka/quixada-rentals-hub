using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Xml;

public sealed class XmlFeedGenerator
{
    public string Generate(IEnumerable<ListingRecord> listings, DateTimeOffset generatedAtUtc)
    {
        var root = new XElement(
            "listings",
            new XAttribute("generatedAtUtc", generatedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)));

        foreach (var listing in listings)
        {
            var element = new XElement("listing");

            element.Add(new XElement("id", listing.Id));

            AddIfNotEmpty(element, "externalId", listing.ExternalId);
            AddIfNotEmpty(element, "sourceType", listing.SourceType);
            element.Add(new XElement("title", listing.Title));
            AddIfNotEmpty(element, "description", listing.Description);
            AddIfNotEmpty(element, "propertyType", listing.PropertyType);
            AddIfNotEmpty(element, "neighborhood", listing.Neighborhood);
            AddIfNotEmpty(element, "address", listing.Address);

            if (listing.PriceMonthly.HasValue)
            {
                element.Add(new XElement(
                    "priceMonthly",
                    listing.PriceMonthly.Value.ToString("F2", CultureInfo.InvariantCulture)));
            }

            if (listing.CondoFee.HasValue)
            {
                element.Add(new XElement(
                    "condoFee",
                    listing.CondoFee.Value.ToString("F2", CultureInfo.InvariantCulture)));
            }

            if (listing.Bedrooms.HasValue)
            {
                element.Add(new XElement("bedrooms", listing.Bedrooms.Value));
            }

            if (listing.Bathrooms.HasValue)
            {
                element.Add(new XElement("bathrooms", listing.Bathrooms.Value));
            }

            if (listing.ParkingSpaces.HasValue)
            {
                element.Add(new XElement("parkingSpaces", listing.ParkingSpaces.Value));
            }

            if (listing.AreaSqm.HasValue)
            {
                element.Add(new XElement(
                    "areaSqm",
                    listing.AreaSqm.Value.ToString("F2", CultureInfo.InvariantCulture)));
            }

            if (listing.Furnished.HasValue)
            {
                element.Add(new XElement("furnished", listing.Furnished.Value ? "true" : "false"));
            }

            AddIfNotEmpty(element, "contactName", listing.ContactName);
            AddIfNotEmpty(element, "contactPhone", listing.ContactPhone);
            element.Add(new XElement("status", listing.Status));

            if (listing.ExpiresAt.HasValue)
            {
                element.Add(new XElement("expiresAtUtc", FormatUtc(listing.ExpiresAt.Value)));
            }

            element.Add(new XElement("createdAtUtc", FormatUtc(listing.CreatedAt)));

            root.Add(element);
        }

        var document = new XDocument(new XDeclaration("1.0", "utf-8", null), root);

        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            OmitXmlDeclaration = false
        };

        using var memoryStream = new MemoryStream();
        using (var writer = XmlWriter.Create(memoryStream, settings))
        {
            document.Save(writer);
        }

        return Encoding.UTF8.GetString(memoryStream.ToArray());
    }

    private static void AddIfNotEmpty(XElement parent, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            parent.Add(new XElement(name, value));
        }
    }

    private static string FormatUtc(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return new DateTimeOffset(utc, TimeSpan.Zero).ToString("O", CultureInfo.InvariantCulture);
    }
}
