using QuixadaRentals.Api.Parsing;

namespace QuixadaRentals.Tests;

public class ListingMessageParserTests
{
    private readonly ListingMessageParser _parser = new();

    [Fact]
    public void Parse_DeveExtrairTodosOsCamposDeAnuncioCompletoNoWhatsApp()
    {
        const string message =
            "Alugo kitnet mobiliada no Planalto Universitário, 1 quarto, R$ 650,00. Chamar no zap: (88) 99988-7766";

        var result = _parser.Parse(message);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Listing);
        Assert.Equal(650.00m, result.Listing.PriceMonthly);
        Assert.Equal("Planalto Universitário", result.Listing.Neighborhood);
        Assert.Equal("kitnet", result.Listing.PropertyType);
        Assert.Equal((short)1, result.Listing.Bedrooms);
        Assert.Equal("88999887766", result.Listing.ContactPhone);
        Assert.Equal(64, result.Listing.ContentHash.Length);
        Assert.Contains("Kitnet", result.Listing.Title);
    }

    [Fact]
    public void Parse_DeveAceitarTelefoneSemDddEPrecoComSeparadorDeMilhar()
    {
        const string message =
            "Casa disponível no Centro de Quixadá com 3 quartos, aluguel 1.200 reais. Tratar: 99876-5432";

        var result = _parser.Parse(message);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Listing);
        Assert.Equal(1200m, result.Listing.PriceMonthly);
        Assert.Equal("Centro", result.Listing.Neighborhood);
        Assert.Equal("casa", result.Listing.PropertyType);
        Assert.Equal((short)3, result.Listing.Bedrooms);
        Assert.Equal("88998765432", result.Listing.ContactPhone);
    }

    [Fact]
    public void Parse_DeveExtrairQuartosPorExtensoELinkWhatsApp()
    {
        const string message =
            "Apartamento com dois quartos no Combate, valor: 950/mês. Fale em https://wa.me/5588991234567";

        var result = _parser.Parse(message);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Listing);
        Assert.Equal(950m, result.Listing.PriceMonthly);
        Assert.Equal("Combate", result.Listing.Neighborhood);
        Assert.Equal("apartamento", result.Listing.PropertyType);
        Assert.Equal((short)2, result.Listing.Bedrooms);
        Assert.Equal("88991234567", result.Listing.ContactPhone);
    }

    [Fact]
    public void Parse_DeveAceitarOfertaSemPrecoComoACombinar()
    {
        const string message =
            "Alugo casa no Irajá com 2 quartos, contrato por 12 meses. Contato: (88) 99911-2233";

        var result = _parser.Parse(message);

        Assert.True(result.IsValid);
        Assert.Equal(MessageIntent.Offer, result.Intent);
        Assert.NotNull(result.Listing);
        Assert.Null(result.Listing.PriceMonthly);
        Assert.Equal("88999112233", result.Listing.ContactPhone);
    }

    [Fact]
    public void Parse_DeveRetornarErroEmPortuguesQuandoFaltarTelefoneESemConfundirComCep()
    {
        const string message =
            "Alugo kitnet no Campo Novo, CEP 63900-000, R$ 550,00. Interessados chamar no privado.";

        var result = _parser.Parse(message);

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("telefone de contato", result.ErrorMessage);
        Assert.DoesNotContain("preço mensal", result.ErrorMessage);
    }

    [Fact]
    public void Parse_DeveRetornarErroApenasDoTelefoneQuandoOfertaNaoTemPrecoNemTelefone()
    {
        const string message = "Alugo casa ótima perto da praça no Centro com 2 quartos.";

        var result = _parser.Parse(message);

        Assert.False(result.IsValid);
        Assert.False(result.IsIgnored);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("telefone de contato", result.ErrorMessage);
        Assert.DoesNotContain("preço mensal", result.ErrorMessage);
    }

    [Fact]
    public void Parse_DeveGerarMesmoContentHashParaMensagensDuplicadasComVariacaoDeFormatacao()
    {
        const string message1 =
            "ALUGO Kitnet no Planalto Universitário! 1 quarto, R$ 700,00. Zap: (88) 99999-1234";
        const string message2 =
            "alugo kitnet no planalto universitario, 1 quarto r$ 700,00 zap 88999991234";

        var result1 = _parser.Parse(message1);
        var result2 = _parser.Parse(message2);

        Assert.True(result1.IsValid);
        Assert.True(result2.IsValid);
        Assert.Equal(result1.Listing!.ContentHash, result2.Listing!.ContentHash);
    }

    [Fact]
    public void SplitMessages_DeveSepararMultiplasMensagensPorDelimitador()
    {
        const string block = """
            Alugo casa no Centro, R$ 900, zap 88999991111
            ---
            Kitnet no Combate, R$ 600, zap 88999992222
            """;

        var messages = ListingMessageParser.SplitMessages(block);

        Assert.Equal(2, messages.Count);
        Assert.Contains("Centro", messages[0]);
        Assert.Contains("Combate", messages[1]);
    }
}
