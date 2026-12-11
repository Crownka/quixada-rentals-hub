using QuixadaRentals.Api.Parsing;

namespace QuixadaRentals.Api.Repositories;

public sealed record ListingSearchClause(string Sql, IReadOnlyDictionary<string, object> Parameters);

/// <summary>
/// Monta a cláusula SQL da busca livre (GET /api/listings?q=...).
/// Cada termo precisa aparecer em pelo menos uma das colunas pesquisáveis (AND entre termos,
/// OR entre colunas), ignorando maiúsculas/minúsculas e acentos sem depender da extensão unaccent.
/// </summary>
public static class ListingSearchSqlBuilder
{
    public const int MaxQueryLength = 200;
    public const int MaxTerms = 8;

    // Pares de mesmo tamanho para translate(). Maiúsculas acentuadas ficam na lista para que
    // lower() funcione mesmo em bancos com collation "C" (que só converte ASCII).
    public const string AccentedCharacters = "áàâãäéèêëíìîïóòôõöúùûüçñÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ";
    public const string PlainCharacters = "aaaaaeeeeiiiiooooouuuucnAAAAAEEEEIIIIOOOOOUUUUCN";

    private static readonly string[] SearchableColumns =
    [
        "title",
        "description",
        "neighborhood",
        "property_type",
        "raw_payload"
    ];

    private static readonly char[] TermSeparators = [' ', '\t', '\r', '\n', ',', ';'];

    public static IReadOnlyList<string> Tokenize(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var normalized = ContentHashGenerator.RemoveDiacriticsAndLower(query);

        return normalized
            .Split(TermSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Select(TrimNonAlphanumericEdges)
            .Where(term => term.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxTerms)
            .ToList();
    }

    public static ListingSearchClause Build(IReadOnlyList<string> terms)
    {
        ArgumentNullException.ThrowIfNull(terms);

        var parameters = new Dictionary<string, object>();
        var termClauses = new List<string>(terms.Count);

        for (var i = 0; i < terms.Count; i++)
        {
            var parameterName = $"q{i}";
            parameters[parameterName] = $"%{EscapeLikePattern(terms[i])}%";

            var columnClauses = SearchableColumns
                .Select(column => $"{NormalizedColumnExpression(column)} LIKE @{parameterName}");

            termClauses.Add($"({string.Join(" OR ", columnClauses)})");
        }

        return new ListingSearchClause(string.Join(" AND ", termClauses), parameters);
    }

    public static string NormalizedColumnExpression(string column)
    {
        return $"lower(translate(coalesce({column}, ''), '{AccentedCharacters}', '{PlainCharacters}'))";
    }

    public static string EscapeLikePattern(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }

    private static string TrimNonAlphanumericEdges(string term)
    {
        var start = 0;
        var end = term.Length - 1;

        while (start <= end && !char.IsLetterOrDigit(term[start]))
        {
            start++;
        }

        while (end >= start && !char.IsLetterOrDigit(term[end]))
        {
            end--;
        }

        return start > end ? string.Empty : term[start..(end + 1)];
    }
}
