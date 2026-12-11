using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Services;
using QuixadaRentals.Api.Xml;

namespace QuixadaRentals.Tests;

public class WhatsAppIngestionPipelineTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 10, 23, 30, 0, TimeSpan.Zero);

    private static IngestionService CreateService(InMemoryIngestionRepository repository)
    {
        return new IngestionService(
            repository,
            new ListingMessageParser(),
            new XmlListingParser(),
            new FixedTimeProvider(FixedUtcNow));
    }

    [Fact]
    public async Task ExportDeWhatsApp_DeveImportarOfertasEResumirIgnoradasEmUmUnicoLog()
    {
        const string export = """
            10/12/2026 18:00 - +55 88 99999-1111: Alugo casa no Centro, 2 quartos, R$ 900
            10/12/2026 18:05 - Maria: Procuro kitnet até 600 reais
            10/12/2026 18:06 - Pedro: Bom dia, pessoal!
            10/12/2026 18:07 - Joana: Alugo apto no Irajá, R$ 800, zap 88999990000
            10/12/2026 18:08 - Joana: Alugo apto no Irajá, R$ 800, zap 88999990000
            10/12/2026 18:09 - Lucas: Alugo kitnet no Combate, R$ 500
            01/09/2026 10:00 - Ana: Alugo casa no Combate, R$ 700, zap 88999992222
            """;

        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);
        var messages = new WhatsAppExportParser().Parse(export);

        var response = await service.IngestMessagesAsync(
            messages,
            "grupo-teste",
            new MessageIngestionOptions { MaxMessageAgeDays = 30 });

        Assert.Equal(7, messages.Count);
        Assert.Equal("completed", response.Status);
        Assert.Equal(7, response.TotalItems);
        Assert.Equal(7, response.ProcessedItems);
        Assert.Equal(2, response.CreatedItems);
        Assert.Equal(1, response.DuplicateItems);
        Assert.Equal(1, response.FailedItems);
        Assert.Equal(3, response.IgnoredItems);

        // Ignoradas não aparecem item a item na resposta.
        Assert.Equal(4, response.Items.Count);

        // Logs: 2 criados (info) + 1 duplicado (warning) + 1 falha (error) + 1 resumo de ignoradas (info).
        Assert.Equal(5, repository.Logs.Count);
        Assert.Equal(1, repository.Logs.Count(l => l.Level == "warning"));
        Assert.Equal(1, repository.Logs.Count(l => l.Level == "error"));
        Assert.Equal(3, repository.Logs.Count(l => l.Level == "info"));

        // Nenhum log individual para as mensagens ignoradas (procura, casual ou antiga).
        Assert.DoesNotContain(repository.Logs, l => l.RawSnippet?.Contains("Procuro") == true);
        Assert.DoesNotContain(repository.Logs, l => l.RawSnippet?.Contains("Bom dia") == true);
        Assert.DoesNotContain(repository.Logs, l => l.RawSnippet?.Contains("Combate, R$ 700") == true);

        var summary = Assert.Single(repository.Logs, l => l.Message.Contains("ignorada(s)"));
        Assert.Equal("info", summary.Level);
        Assert.Null(summary.RawSnippet);
        Assert.Contains("1 de procura de imóvel", summary.Message);
        Assert.Contains("1 sem indício de oferta de aluguel", summary.Message);
        Assert.Contains("1 com mais de 30 dias", summary.Message);

        var batch = Assert.Single(repository.Batches);
        Assert.Equal("completed", batch.Status);
        Assert.Equal(7, batch.ProcessedItems);
        Assert.Equal(2, batch.CreatedItems);
        Assert.Equal(1, batch.FailedItems);
    }

    [Fact]
    public async Task ExportDeWhatsApp_DeveUsarTelefoneEDataDoRemetenteNoAnuncio()
    {
        const string export =
            "10/12/2026 18:00 - +55 88 99999-1111: Alugo casa no Centro, 2 quartos, R$ 900";

        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        await service.IngestMessagesAsync(
            new WhatsAppExportParser().Parse(export),
            "grupo-teste",
            new MessageIngestionOptions { MaxMessageAgeDays = 30 });

        var listing = Assert.Single(repository.Listings);
        Assert.Equal("88999991111", listing.ContactPhone);
        Assert.Equal(900m, listing.PriceMonthly);
        Assert.Equal(new DateTime(2026, 12, 10, 21, 0, 0, DateTimeKind.Utc), listing.PublishedAt);
        Assert.Equal(FixedUtcNow.UtcDateTime.AddDays(30), listing.ExpiresAt);
    }

    [Fact]
    public async Task ExportDeWhatsApp_ComSomenteConversasDeveGravarApenasUmLogDeResumo()
    {
        const string export = """
            10/12/2026 18:05 - Maria: Procuro kitnet até 600 reais
            10/12/2026 18:06 - Pedro: Bom dia, pessoal!
            10/12/2026 18:07 - Rita: Alguém sabe de casa pra alugar?
            """;

        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        var response = await service.IngestMessagesAsync(
            new WhatsAppExportParser().Parse(export),
            "grupo-teste",
            new MessageIngestionOptions { MaxMessageAgeDays = 30 });

        Assert.Equal(0, response.CreatedItems);
        Assert.Equal(3, response.IgnoredItems);
        Assert.Empty(response.Items);

        var log = Assert.Single(repository.Logs);
        Assert.Equal("info", log.Level);
        Assert.Contains("3 mensagem(ns) ignorada(s)", log.Message);
        Assert.Empty(repository.Listings);
    }

    [Fact]
    public async Task Webhook_ComMensagemIgnoradaNaoDeveTocarNoBanco()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        var response = await service.IngestMessagesAsync(
            [new IncomingMessage { Text = "Procuro casa no Centro", SenderPhone = "88999990000", ExternalId = "X1" }],
            "webhook:grupo",
            new MessageIngestionOptions { PersistWhenAllIgnored = false });

        Assert.Equal("ignored", response.Status);
        Assert.Equal(1, response.IgnoredItems);
        Assert.Equal(Guid.Empty, response.BatchId);
        Assert.Empty(repository.Batches);
        Assert.Empty(repository.Logs);
        Assert.Empty(repository.Listings);
    }

    [Fact]
    public async Task Webhook_DeveDeduplicarPorExternalIdMesmoComTextoDiferente()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);
        var options = new MessageIngestionOptions { PersistWhenAllIgnored = false };

        var first = await service.IngestMessagesAsync(
            [new IncomingMessage
            {
                Text = "Alugo kitnet no Centro, R$ 600",
                SenderPhone = "88999991234",
                SenderName = "João",
                ExternalId = "3EB0A1"
            }],
            "webhook:grupo",
            options);

        var second = await service.IngestMessagesAsync(
            [new IncomingMessage
            {
                Text = "Alugo kitnet no Centro, R$ 650 (editado)",
                SenderPhone = "88999991234",
                ExternalId = "3EB0A1"
            }],
            "webhook:grupo",
            options);

        Assert.Equal(1, first.CreatedItems);
        Assert.Equal(0, second.CreatedItems);
        Assert.Equal(1, second.DuplicateItems);

        var listing = Assert.Single(repository.Listings);
        Assert.Equal("3EB0A1", listing.ExternalId);
        Assert.Equal("João", listing.ContactName);
        Assert.Equal("88999991234", listing.ContactPhone);
        Assert.Contains(repository.Logs, l => l.Level == "warning" && l.Message.Contains("external_id"));
    }

    [Fact]
    public async Task IngestTextAsync_DeveContabilizarIgnoradasSemLogIndividual()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        var response = await service.IngestTextAsync(
            [
                "Procuro casa no Centro, zap 88999990000",
                "Alugo kitnet no Combate, R$ 550, zap 88999991234"
            ],
            "teste");

        Assert.Equal(1, response.CreatedItems);
        Assert.Equal(1, response.IgnoredItems);
        Assert.Equal(2, response.ProcessedItems);
        Assert.DoesNotContain(repository.Logs, l => l.RawSnippet?.Contains("Procuro") == true);
    }

    [Fact]
    public async Task OfertaSemPrecoDeveSerSalvaComPrecoNulo()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        var response = await service.IngestTextAsync(
            ["Alugo casa no Centro, 3 quartos, valor no privado. Zap 88 99999-1234"],
            "teste");

        Assert.Equal(1, response.CreatedItems);
        var listing = Assert.Single(repository.Listings);
        Assert.Null(listing.PriceMonthly);
        Assert.Equal("88999991234", listing.ContactPhone);
    }
}
