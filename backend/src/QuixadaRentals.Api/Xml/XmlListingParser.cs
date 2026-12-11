using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using QuixadaRentals.Api.Parsing;

namespace QuixadaRentals.Api.Xml;

public sealed class XmlListingParseBatchResult
{
    public bool IsDocumentValid { get; init; }

    public string? DocumentError { get; init; }

    public IReadOnlyList<MessageParseResult> Items { get; init; } = [];
}

public sealed class XmlListingParser
{
    public XmlListingParseBatchResult Parse(string? rawXml)
    {
        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return new XmlListingParseBatchResult
            {
                IsDocumentValid = false,
                DocumentError = "O conteúdo XML enviado está vazio."
            };
        }

        XDocument document;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using var stringReader = new StringReader(rawXml.Trim());
            using var xmlReader = XmlReader.Create(stringReader, settings);
            document = XDocument.Load(xmlReader);
        }
        catch (XmlException ex)
        {
            return new XmlListingParseBatchResult
            {
                IsDocumentValid = false,
                DocumentError = $"XML malformado na linha {ex.LineNumber}, posição {ex.LinePosition}: {ex.Message}"
            };
        }

        var root = document.Root;
        if (root is null || !root.Name.LocalName.Equals("listings", StringComparison.OrdinalIgnoreCase))
        {
            return new XmlListingParseBatchResult
            {
                IsDocumentValid = false,
                DocumentError = "Estrutura XML inválida: o elemento raiz esperado é '<listings>'."
            };
        }

        var listingElements = root.Elements()
            .Where(e => e.Name.LocalName.Equals("listing", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (listingElements.Count == 0)
        {
            return new XmlListingParseBatchResult
            {
                IsDocumentValid = false,
                DocumentError = "Estrutura XML inválida: nenhum elemento '<listing>' encontrado dentro de '<listings>'."
            };
        }

        var items = listingElements.Select(ParseListingElement).ToList();

        return new XmlListingParseBatchResult
        {
            IsDocumentValid = true,
            Items = items
        };
    }

    private static MessageParseResult ParseListingElement(XElement element)
    {
        var errors = new List<string>();
        var rawXmlItem = element.ToString(SaveOptions.DisableFormatting);

        var externalId = GetValue(element, "externalId", "external_id");
        var title = GetValue(element, "title", "titulo");
        var description = GetValue(element, "description", "descricao");
        var propertyType = GetValue(element, "propertyType", "property_type", "tipo");
        var neighborhood = GetValue(element, "neighborhood", "bairro");
        var address = GetValue(element, "address", "endereco");
        var contactName = GetValue(element, "contactName", "contact_name", "contato");
        var rawPhone = GetValue(element, "contactPhone", "contact_phone", "telefone", "phone");
        var rawPrice = GetValue(element, "priceMonthly", "price_monthly", "price", "preco");
        var rawCondoFee = GetValue(element, "condoFee", "condo_fee", "condominio");
        var rawBedrooms = GetValue(element, "bedrooms", "quartos");
        var rawBathrooms = GetValue(element, "bathrooms", "banheiros");
        var rawParking = GetValue(element, "parkingSpaces", "parking_spaces", "vagas");
        var rawArea = GetValue(element, "areaSqm", "area_sqm", "area");
        var rawFurnished = GetValue(element, "furnished", "mobiliado");

        decimal? priceMonthly = null;
        if (string.IsNullOrWhiteSpace(rawPrice))
        {
            errors.Add("Campo obrigatório ausente no XML: preço mensal (<priceMonthly>).");
        }
        else if (!TryParseFlexibleDecimal(rawPrice, out var parsedPrice) || parsedPrice <= 0m)
        {
            errors.Add($"Valor inválido para preço mensal no XML: '{rawPrice}'.");
        }
        else
        {
            priceMonthly = decimal.Round(parsedPrice, 2);
        }

        string? normalizedPhone = null;
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            errors.Add("Campo obrigatório ausente no XML: telefone de contato (<contactPhone>).");
        }
        else
        {
            normalizedPhone = ListingMessageParser.NormalizePhoneNumber(rawPhone);
            if (normalizedPhone is null)
            {
                errors.Add($"Telefone de contato inválido no XML: '{rawPhone}'.");
            }
        }

        decimal? condoFee = null;
        if (!string.IsNullOrWhiteSpace(rawCondoFee))
        {
            if (TryParseFlexibleDecimal(rawCondoFee, out var parsedCondo) && parsedCondo >= 0m)
            {
                condoFee = decimal.Round(parsedCondo, 2);
            }
            else
            {
                errors.Add($"Valor inválido para condomínio no XML: '{rawCondoFee}'.");
            }
        }

        short? bedrooms = ParseOptionalNonNegativeShort(rawBedrooms, "quartos", errors);
        short? bathrooms = ParseOptionalNonNegativeShort(rawBathrooms, "banheiros", errors);
        short? parkingSpaces = ParseOptionalNonNegativeShort(rawParking, "vagas", errors);

        decimal? areaSqm = null;
        if (!string.IsNullOrWhiteSpace(rawArea))
        {
            if (TryParseFlexibleDecimal(rawArea, out var parsedArea) && parsedArea >= 0m)
            {
                areaSqm = decimal.Round(parsedArea, 2);
            }
            else
            {
                errors.Add($"Valor inválido para área em m² no XML: '{rawArea}'.");
            }
        }

        bool? furnished = null;
        if (!string.IsNullOrWhiteSpace(rawFurnished))
        {
            if (TryParseFlexibleBool(rawFurnished, out var parsedBool))
            {
                furnished = parsedBool;
            }
            else
            {
                errors.Add($"Valor booleano inválido para mobiliado no XML: '{rawFurnished}'.");
            }
        }

        var resolvedTitle = !string.IsNullOrWhiteSpace(title)
            ? title
            : BuildFallbackTitle(propertyType, neighborhood);

        var contentHash = ContentHashGenerator.ComputeForStructured(
            resolvedTitle,
            description,
            propertyType,
            neighborhood,
            priceMonthly,
            bedrooms,
            normalizedPhone ?? rawPhone);

        var parsedListing = new ParsedListingData
        {
            ExternalId = externalId,
            Title = resolvedTitle,
            Description = description,
            PropertyType = propertyType?.ToLowerInvariant(),
            Neighborhood = neighborhood,
            Address = address,
            PriceMonthly = priceMonthly,
            CondoFee = condoFee,
            Bedrooms = bedrooms,
            Bathrooms = bathrooms,
            ParkingSpaces = parkingSpaces,
            AreaSqm = areaSqm,
            Furnished = furnished,
            ContactName = contactName,
            ContactPhone = normalizedPhone,
            ContentHash = contentHash,
            RawPayload = rawXmlItem
        };

        return new MessageParseResult
        {
            IsValid = errors.Count == 0,
            Listing = parsedListing,
            Errors = errors
        };
    }

    private static string? GetValue(XElement parent, params string[] names)
    {
        foreach (var name in names)
        {
            var child = parent.Elements()
                .FirstOrDefault(e => e.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (child is not null)
            {
                var value = child.Value.Trim();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        return null;
    }

    private static short? ParseOptionalNonNegativeShort(string? raw, string fieldLabel, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (short.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0)
        {
            return parsed;
        }

        errors.Add($"Valor inválido para {fieldLabel} no XML: '{raw}'.");
        return null;
    }

    private static bool TryParseFlexibleDecimal(string raw, out decimal value)
    {
        var cleaned = raw.Trim().Replace("R$", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();

        if (cleaned.Contains(',') && cleaned.Contains('.'))
        {
            // Se a virgula vier depois do ponto, trata como formato pt-BR (1.200,50).
            cleaned = cleaned.LastIndexOf(',') > cleaned.LastIndexOf('.')
                ? cleaned.Replace(".", string.Empty).Replace(',', '.')
                : cleaned.Replace(",", string.Empty);
        }
        else if (cleaned.Contains(','))
        {
            cleaned = cleaned.Replace(',', '.');
        }

        return decimal.TryParse(
            cleaned,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static bool TryParseFlexibleBool(string raw, out bool value)
    {
        switch (raw.Trim().ToLowerInvariant())
        {
            case "true":
            case "1":
            case "sim":
            case "yes":
                value = true;
                return true;
            case "false":
            case "0":
            case "nao":
            case "não":
            case "no":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }

    private static string BuildFallbackTitle(string? propertyType, string? neighborhood)
    {
        var typePart = string.IsNullOrWhiteSpace(propertyType)
            ? "Imóvel para aluguel"
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(propertyType.Replace('_', ' '));

        return string.IsNullOrWhiteSpace(neighborhood)
            ? typePart
            : $"{typePart} - {neighborhood}";
    }
}
