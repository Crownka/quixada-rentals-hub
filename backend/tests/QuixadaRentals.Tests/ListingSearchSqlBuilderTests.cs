using QuixadaRentals.Api.Repositories;

namespace QuixadaRentals.Tests;

public class ListingSearchSqlBuilderTests
{
    [Fact]
    public void Tokenize_DeveNormalizarAcentosCaixaEDividirEmVariosTermos()
    {
        var terms = ListingSearchSqlBuilder.Tokenize("  Kitnet,  PLANALTO Universitário?  ");

        Assert.Equal(new[] { "kitnet", "planalto", "universitario" }, terms);
    }

    [Fact]
    public void Tokenize_DeveRemoverDuplicadosELimitarQuantidadeDeTermos()
    {
        var terms = ListingSearchSqlBuilder.Tokenize("casa CASA a b c d e f g h i j");

        Assert.Equal(ListingSearchSqlBuilder.MaxTerms, terms.Count);
        Assert.Single(terms, t => t == "casa");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?!,;")]
    public void Tokenize_DeveRetornarVazioParaConsultaSemTermosUteis(string? query)
    {
        Assert.Empty(ListingSearchSqlBuilder.Tokenize(query));
    }

    [Fact]
    public void Build_DeveUsarAndEntreTermosEOrEntreColunas()
    {
        var clause = ListingSearchSqlBuilder.Build(["kitnet", "centro"]);

        Assert.Equal(2, clause.Parameters.Count);
        Assert.Equal("%kitnet%", clause.Parameters["q0"]);
        Assert.Equal("%centro%", clause.Parameters["q1"]);

        Assert.Contains("LIKE @q0", clause.Sql);
        Assert.Contains("LIKE @q1", clause.Sql);

        // Cada termo gera um grupo com as 5 colunas (4 "OR" por grupo) e os grupos são unidos por AND.
        Assert.Equal(1, CountOccurrences(clause.Sql, ") AND ("));
        Assert.Equal(8, CountOccurrences(clause.Sql, " OR "));

        foreach (var column in new[] { "title", "description", "neighborhood", "property_type", "raw_payload" })
        {
            Assert.Contains($"coalesce({column}, '')", clause.Sql);
        }
    }

    [Fact]
    public void Build_DeveEscaparCaracteresCuringaDoLike()
    {
        var clause = ListingSearchSqlBuilder.Build(["100%", "a_b", @"x\y"]);

        Assert.Equal(@"%100\%%", clause.Parameters["q0"]);
        Assert.Equal(@"%a\_b%", clause.Parameters["q1"]);
        Assert.Equal(@"%x\\y%", clause.Parameters["q2"]);
    }

    [Fact]
    public void Build_NaoDeveInterpolarTextoDoUsuarioNoSql()
    {
        var clause = ListingSearchSqlBuilder.Build(["'; drop table listings; --"]);

        Assert.DoesNotContain("drop table", clause.Sql);
        Assert.Contains("@q0", clause.Sql);
    }

    [Fact]
    public void ListasDeTranslateDevemTerOMesmoTamanho()
    {
        // translate() do PostgreSQL exige as duas listas com o mesmo número de caracteres.
        Assert.Equal(
            ListingSearchSqlBuilder.AccentedCharacters.Length,
            ListingSearchSqlBuilder.PlainCharacters.Length);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;

        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
