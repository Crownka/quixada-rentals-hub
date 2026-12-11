using System.Text.Json;
using QuixadaRentals.Api.Parsing;

namespace QuixadaRentals.Tests;

public class WhatsAppWebhookParserTests
{
    private readonly WhatsAppWebhookParser _parser = new();

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [Fact]
    public void Parse_DeveLerPayloadMessagesUpsertDaEvolutionApi()
    {
        var payload = Json("""
            {
              "event": "messages.upsert",
              "instance": "coletor-quixada",
              "groupName": "Aluguéis Quixadá",
              "data": {
                "key": {
                  "remoteJid": "120363025246125486@g.us",
                  "fromMe": false,
                  "id": "3EB0A1B2C3D4E5F6",
                  "participant": "5588999991234@s.whatsapp.net"
                },
                "pushName": "João da Kitnet",
                "message": { "conversation": "Alugo kitnet no Centro, R$ 600" },
                "messageTimestamp": 1765380000
              }
            }
            """);

        var result = _parser.Parse(payload);

        Assert.False(result.IsIgnored);
        Assert.Equal("Aluguéis Quixadá", result.GroupName);
        Assert.Equal("coletor-quixada", result.InstanceName);

        var message = result.Message!;
        Assert.Equal("Alugo kitnet no Centro, R$ 600", message.Text);
        Assert.Equal("88999991234", message.SenderPhone);
        Assert.Equal("João da Kitnet", message.SenderName);
        Assert.Equal("3EB0A1B2C3D4E5F6", message.ExternalId);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765380000).UtcDateTime, message.SentAtUtc);
    }

    [Fact]
    public void Parse_DeveLerTextoDeExtendedTextMessageEEventoEmMaiusculas()
    {
        var payload = Json("""
            {
              "event": "MESSAGES_UPSERT",
              "data": {
                "key": { "remoteJid": "120363@g.us", "id": "ABC", "participant": "5588998887777:12@s.whatsapp.net" },
                "message": { "extendedTextMessage": { "text": "Casa para alugar no Combate, R$ 1.000" } }
              }
            }
            """);

        var result = _parser.Parse(payload);

        Assert.False(result.IsIgnored);
        Assert.Equal("Casa para alugar no Combate, R$ 1.000", result.Message!.Text);
        Assert.Equal("88998887777", result.Message.SenderPhone);
        Assert.Equal("120363@g.us", result.GroupName);
    }

    [Fact]
    public void Parse_DeveLerPayloadSimples()
    {
        var payload = Json("""
            {
              "text": "Alugo apto no Irajá, R$ 800",
              "senderPhone": "+55 88 99111-2222",
              "groupName": "Imóveis Quixadá",
              "externalId": "msg-001",
              "senderName": "Paulo"
            }
            """);

        var result = _parser.Parse(payload);

        Assert.False(result.IsIgnored);
        Assert.Equal("Imóveis Quixadá", result.GroupName);
        Assert.Equal("Alugo apto no Irajá, R$ 800", result.Message!.Text);
        Assert.Equal("88991112222", result.Message.SenderPhone);
        Assert.Equal("msg-001", result.Message.ExternalId);
        Assert.Equal("Paulo", result.Message.SenderName);
    }

    [Fact]
    public void Parse_DeveIgnorarEventosQueNaoSaoMessagesUpsert()
    {
        var payload = Json("""{ "event": "connection.update", "data": { "state": "open" } }""");

        var result = _parser.Parse(payload);

        Assert.True(result.IsIgnored);
        Assert.Null(result.Message);
        Assert.Contains("messages.upsert", result.IgnoreReason);
    }

    [Fact]
    public void Parse_DeveIgnorarMensagemSemTexto()
    {
        var payload = Json("""
            {
              "event": "messages.upsert",
              "data": {
                "key": { "remoteJid": "120363@g.us", "id": "IMG1", "participant": "5588999991234@s.whatsapp.net" },
                "message": { "stickerMessage": { "url": "https://exemplo" } }
              }
            }
            """);

        var result = _parser.Parse(payload);

        Assert.True(result.IsIgnored);
        Assert.Contains("sem conteúdo de texto", result.IgnoreReason);
    }

    [Fact]
    public void Parse_DeveIgnorarStatusBroadcast()
    {
        var payload = Json("""
            {
              "event": "messages.upsert",
              "data": {
                "key": { "remoteJid": "status@broadcast", "id": "S1" },
                "message": { "conversation": "Alugo casa, R$ 500, 88999991234" }
              }
            }
            """);

        Assert.True(_parser.Parse(payload).IsIgnored);
    }

    [Fact]
    public void Parse_DeveIgnorarPayloadQueNaoEhObjeto()
    {
        var result = _parser.Parse(Json("[1, 2, 3]"));

        Assert.True(result.IsIgnored);
    }

    [Theory]
    [InlineData("5588999991234@s.whatsapp.net", "88999991234")]
    [InlineData("5588999991234:7@s.whatsapp.net", "88999991234")]
    [InlineData("+55 (88) 99999-1234", "88999991234")]
    [InlineData("123456789012345@lid", null)]
    [InlineData("120363025246125486@g.us", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NormalizeSenderPhone_DeveExtrairTelefoneDeJidOuTextoLivre(string? raw, string? expected)
    {
        Assert.Equal(expected, WhatsAppWebhookParser.NormalizeSenderPhone(raw));
    }
}
