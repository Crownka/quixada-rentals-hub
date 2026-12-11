using QuixadaRentals.Api.Parsing;

namespace QuixadaRentals.Tests;

public class WhatsAppExportParserTests
{
    private readonly WhatsAppExportParser _parser = new();

    [Fact]
    public void Parse_DeveLerFormatoAndroidComTelefoneNoRemetenteEData()
    {
        const string export =
            "10/12/2026 14:30 - +55 88 99999-1234: Alugo kitnet no Centro, R$ 600. Zap 88999991234";

        var messages = _parser.Parse(export);

        var message = Assert.Single(messages);
        Assert.Equal("Alugo kitnet no Centro, R$ 600. Zap 88999991234", message.Text);
        Assert.Equal("88999991234", message.SenderPhone);
        Assert.Null(message.SenderName);

        // 14:30 em UTC-3 equivale a 17:30 UTC.
        Assert.Equal(new DateTime(2026, 12, 10, 17, 30, 0, DateTimeKind.Utc), message.SentAtUtc);
    }

    [Fact]
    public void Parse_DeveAgruparMensagensDeVariasLinhas()
    {
        const string export = """
            10/12/2026 14:30 - João Silva: Alugo casa no Combate
            2 quartos, garagem

            R$ 900,00 - zap 88999991111
            10/12/2026 14:35 - Maria: Bom dia pessoal
            """;

        var messages = _parser.Parse(export);

        Assert.Equal(2, messages.Count);
        Assert.Equal("João Silva", messages[0].SenderName);
        Assert.Null(messages[0].SenderPhone);
        Assert.Contains("Alugo casa no Combate", messages[0].Text);
        Assert.Contains("2 quartos, garagem", messages[0].Text);
        Assert.Contains("R$ 900,00 - zap 88999991111", messages[0].Text);
        Assert.Equal("Bom dia pessoal", messages[1].Text);
    }

    [Fact]
    public void Parse_DeveDescartarLinhasDeSistemaMidiaEMensagensApagadas()
    {
        const string export = """
            10/12/2026 10:00 - As mensagens e ligações são protegidas com a criptografia de ponta a ponta.
            10/12/2026 10:01 - Pedro criou o grupo "Aluguéis Quixadá"
            10/12/2026 10:02 - +55 88 98888-7777 entrou usando o link de convite do grupo
            10/12/2026 10:03 - Ana: <Mídia oculta>
            10/12/2026 10:04 - Ana: Esta mensagem foi apagada
            10/12/2026 10:05 - Ana: IMG-20261210-WA0001.jpg (arquivo anexado)
            10/12/2026 10:06 - Ana: Alugo apto no Irajá, R$ 800, zap 88999990000 <Mensagem editada>
            """;

        var messages = _parser.Parse(export);

        var message = Assert.Single(messages);
        Assert.Equal("Alugo apto no Irajá, R$ 800, zap 88999990000", message.Text);
        Assert.Equal("Ana", message.SenderName);
    }

    [Fact]
    public void Parse_DeveEntenderFormatoIosEAnoComDoisDigitos()
    {
        const string export = """
            [10/12/26 21:30:15] ~ Carlos: Casa para alugar no Centro, R$ 700
            [10/12/26 21:31:00] Lúcia: Obrigada!
            """;

        var messages = _parser.Parse(export);

        Assert.Equal(2, messages.Count);
        Assert.Equal("Carlos", messages[0].SenderName);
        Assert.Equal(new DateTime(2026, 12, 11, 0, 30, 15, DateTimeKind.Utc), messages[0].SentAtUtc);
    }

    [Fact]
    public void Parse_DeveEntenderFormatoComAmPmEDataComVirgula()
    {
        const string export = "10/12/26, 9:30 PM - Rita: Aluga-se kitnet, R$ 500, 88999995555";

        var messages = _parser.Parse(export);

        var message = Assert.Single(messages);
        Assert.Equal(new DateTime(2026, 12, 11, 0, 30, 0, DateTimeKind.Utc), message.SentAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("texto solto sem cabeçalho de exportação do WhatsApp")]
    public void Parse_DeveRetornarVazioParaConteudoSemFormatoDeExportacao(string? export)
    {
        Assert.Empty(_parser.Parse(export));
    }

    [Fact]
    public void Parse_DeveRemoverCaracteresInvisiveisDeDirecaoEBom()
    {
        var export = "\ufeff\u200e10/12/2026 14:30 - Ana: Alugo casa no Centro, R$ 900, zap 88999991111";

        var messages = _parser.Parse(export);

        Assert.Single(messages);
    }
}
