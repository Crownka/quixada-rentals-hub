using QuixadaRentals.Api.Parsing;

namespace QuixadaRentals.Tests;

public class ListingIntentParserTests
{
    private readonly ListingMessageParser _parser = new();

    [Theory]
    [InlineData("Procuro kitnet até 600 reais, pode ser no Centro. Contato 88 99999-1111")]
    [InlineData("Alguém sabe de casa pra alugar no Combate?")]
    [InlineData("Preciso de vaga em república perto da UFC")]
    [InlineData("Estou procurando apartamento com 2 quartos, zap 88999991234")]
    [InlineData("Quem tem casa para alugar no Planalto Universitário?")]
    [InlineData("Quero alugar uma kitnet no Centro, até R$ 500")]
    public void Parse_DeveIgnorarMensagensDeQuemProcuraImovel(string message)
    {
        var result = _parser.Parse(message, senderPhone: "5588999990000");

        Assert.False(result.IsValid);
        Assert.True(result.IsIgnored);
        Assert.Equal(MessageIntent.Seeking, result.Intent);
        Assert.Null(result.Listing);
        Assert.NotNull(result.IgnoreReason);
    }

    [Theory]
    [InlineData("Bom dia pessoal, tudo bem?")]
    [InlineData("Vendo casa no Centro por 300 mil, zap 88999991234")]
    [InlineData("Alguma novidade sobre o jogo de hoje?")]
    public void Parse_DeveIgnorarConversasCasuaisEVendas(string message)
    {
        var result = _parser.Parse(message, senderPhone: "5588999990000");

        Assert.True(result.IsIgnored);
        Assert.Equal(MessageIntent.Unknown, result.Intent);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Parse_DeveAceitarOfertaSemPrecoQuandoValorEhNoPrivado()
    {
        var result = _parser.Parse("Alugo casa no Centro, 2 quartos, valor no privado. Zap 88 99999-1234");

        Assert.True(result.IsValid);
        Assert.Equal(MessageIntent.Offer, result.Intent);
        Assert.Null(result.Listing!.PriceMonthly);
        Assert.Equal("88999991234", result.Listing.ContactPhone);
    }

    [Fact]
    public void Parse_DeveUsarTelefoneDoRemetenteComoFallback()
    {
        var result = _parser.Parse(
            "Alugo kitnet no Planalto Universitário, 1 quarto, R$ 600",
            senderPhone: "+55 (88) 99777-6655");

        Assert.True(result.IsValid);
        Assert.Equal("88997776655", result.Listing!.ContactPhone);
        Assert.Equal(600m, result.Listing.PriceMonthly);
    }

    [Fact]
    public void Parse_DevePriorizarTelefoneDoCorpoSobreOTelefoneDoRemetente()
    {
        var result = _parser.Parse(
            "Alugo kitnet no Centro, R$ 550. Falar com Maria: (88) 99111-2222",
            senderPhone: "5588999990000");

        Assert.True(result.IsValid);
        Assert.Equal("88991112222", result.Listing!.ContactPhone);
    }

    [Fact]
    public void Parse_DeveFalharSemTelefoneNoCorpoNemNoRemetente()
    {
        var result = _parser.Parse("Alugo kitnet no Centro, R$ 550, chamar no privado");

        Assert.False(result.IsValid);
        Assert.False(result.IsIgnored);
        Assert.Contains("telefone de contato", result.ErrorMessage);
    }

    [Fact]
    public void Parse_NaoDeveTratarMensagemComoOfertaApenasPorTerTelefoneDoRemetente()
    {
        // Sem tipo de imóvel e sem sinal de anúncio: o telefone do remetente não basta.
        var result = _parser.Parse("O aluguel tá muito caro mesmo", senderPhone: "5588999990000");

        Assert.True(result.IsIgnored);
        Assert.Equal(MessageIntent.Unknown, result.Intent);
    }

    [Fact]
    public void Parse_VerboExplicitoDeOfertaPrevaleceSobreMarcadorDeProcura()
    {
        var result = _parser.Parse(
            "Alugo kitnet no Centro, R$ 500, zap 88999991234. Procuro apenas pessoas sem animais.");

        Assert.True(result.IsValid);
        Assert.Equal(MessageIntent.Offer, result.Intent);
    }

    [Fact]
    public void Parse_QuemProcuraInquilinoEhOfertaDeAluguel()
    {
        var result = _parser.Parse("Procuro inquilino para casa no Centro, R$ 700, zap 88999991234");

        Assert.True(result.IsValid);
        Assert.Equal(MessageIntent.Offer, result.Intent);
        Assert.Equal(700m, result.Listing!.PriceMonthly);
    }
}
