using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace QuixadaRentals.Api.Parsing;

public static class ContentHashGenerator
{
    public static string NormalizeForComparison(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var decomposed = input.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    public static string RemoveDiacriticsAndLower(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var decomposed = input.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(ch));
        }

        return builder.ToString();
    }

    public static string ComputeForText(string rawText)
    {
        var normalized = NormalizeForComparison(rawText);
        return ComputeSha256Hex(normalized);
    }

    public static string ComputeForStructured(
        string? title,
        string? description,
        string? propertyType,
        string? neighborhood,
        decimal? priceMonthly,
        short? bedrooms,
        string? contactPhone)
    {
        var canonical = string.Join(
            "|",
            NormalizeForComparison(title),
            NormalizeForComparison(description),
            NormalizeForComparison(propertyType),
            NormalizeForComparison(neighborhood),
            priceMonthly.HasValue ? priceMonthly.Value.ToString("F2", CultureInfo.InvariantCulture) : string.Empty,
            bedrooms.HasValue ? bedrooms.Value.ToString(CultureInfo.InvariantCulture) : string.Empty,
            NormalizeForComparison(contactPhone));

        return ComputeSha256Hex(canonical);
    }

    private static string ComputeSha256Hex(string normalizedPayload)
    {
        var bytes = Encoding.UTF8.GetBytes(normalizedPayload);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
