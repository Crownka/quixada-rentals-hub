using System.Text.Json;
using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Repositories;
using QuixadaRentals.Api.Services;
using QuixadaRentals.Api.Xml;

namespace QuixadaRentals.Tests;

public class IngestionServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 10, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task IngestTextAsync_DeveSalvarValidosIgnorarDuplicadosELogarFalhasComExpiracaoDe30Dias()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        const string existingMessage = "Alugo casa no Combate, 2 quartos, R$ 800,00. Zap: (88) 99911-0001";
        var existingParsed = new ListingMessageParser().Parse(existingMessage).Listing!;
        repository.SeedListing(new ListingRecord
        {
            Id = Guid.NewGuid(),
            SourceType = "whatsapp",
            Title = existingParsed.Title,
            ContentHash = existingParsed.ContentHash,
            PriceMonthly = existingParsed.PriceMonthly,
            ContactPhone = existingParsed.ContactPhone,
            Status = "active"
        });

        var messages = new[]
        {
            "Alugo kitnet no Planalto Universitário, 1 quarto, R$ 650,00. Zap: (88) 99988-7766",
            "ALUGO KITNET no planalto universitario! 1 quarto R$ 650,00 zap 88999887766",
            existingMessage,
            "Casa ótima no Centro com 2 quartos, interessados chamar no inbox",
            "Apartamento 2 quartos no Irajá, valor: 1.050 reais, contato 99777-6655"
        };

        var response = await service.IngestTextAsync(messages, "grupo-quixada");

        Assert.Equal("completed", response.Status);
        Assert.Equal("whatsapp", response.SourceType);
        Assert.Equal(5, response.TotalItems);
        Assert.Equal(5, response.ProcessedItems);
        Assert.Equal(2, response.CreatedItems);
        Assert.Equal(2, response.DuplicateItems);
        Assert.Equal(1, response.FailedItems);

        // 1 seeded + 2 novos inseridos
        Assert.Equal(3, repository.Listings.Count);

        var insertedListings = repository.Listings.Where(l => l.BatchId == response.BatchId).ToList();
        Assert.Equal(2, insertedListings.Count);
        Assert.All(insertedListings, listing =>
        {
            Assert.Equal("active", listing.Status);
            Assert.Equal(FixedUtcNow.UtcDateTime.AddDays(30), listing.ExpiresAt);
            Assert.Equal(DateTimeKind.Utc, listing.ExpiresAt!.Value.Kind);
        });

        Assert.Equal(2, repository.Logs.Count(l => l.Level == "info"));
        Assert.Equal(2, repository.Logs.Count(l => l.Level == "warning"));
        Assert.Equal(1, repository.Logs.Count(l => l.Level == "error"));

        var errorLog = repository.Logs.Single(l => l.Level == "error");
        Assert.Contains("telefone de contato", errorLog.Message);
        Assert.DoesNotContain("preço mensal", errorLog.Message);

        // Garante que o campo details é sempre JSON válido para CAST(@Details AS jsonb)
        Assert.All(repository.Logs, log =>
        {
            Assert.False(string.IsNullOrWhiteSpace(log.Details));
            using var doc = JsonDocument.Parse(log.Details!);
            Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        });
    }

    [Fact]
    public async Task IngestXmlAsync_DeveMarcarLoteComoFailedELogarErroQuandoXmlMalformado()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        const string brokenXml = "<listings><listing><title>Incompleto</listings>";

        var response = await service.IngestXmlAsync(brokenXml, "feed-quebrado.xml");

        Assert.Equal("failed", response.Status);
        Assert.Equal("xml", response.SourceType);
        Assert.Equal(0, response.CreatedItems);
        Assert.Equal(1, response.FailedItems);
        Assert.Contains("XML malformado", response.ErrorSummary!);

        var batch = Assert.Single(repository.Batches);
        Assert.Equal("failed", batch.Status);

        var log = Assert.Single(repository.Logs);
        Assert.Equal("error", log.Level);
        Assert.Equal(response.BatchId, log.BatchId);
        Assert.Contains("XML malformado", log.Message);
        using var detailsDoc = JsonDocument.Parse(log.Details!);
        Assert.Equal("xml_document_validation", detailsDoc.RootElement.GetProperty("stage").GetString());
    }

    [Fact]
    public async Task IngestXmlAsync_DeveProcessarLoteMistoComValidosDuplicadosEIncompletos()
    {
        var repository = new InMemoryIngestionRepository();
        var service = CreateService(repository);

        const string xml = """
            <listings>
              <listing>
                <externalId>xml-1</externalId>
                <title>Casa no Centro</title>
                <propertyType>casa</propertyType>
                <neighborhood>Centro</neighborhood>
                <priceMonthly>900</priceMonthly>
                <bedrooms>2</bedrooms>
                <contactPhone>(88) 99900-1122</contactPhone>
              </listing>
              <listing>
                <externalId>xml-1</externalId>
                <title>Casa no Centro</title>
                <propertyType>casa</propertyType>
                <neighborhood>Centro</neighborhood>
                <priceMonthly>900</priceMonthly>
                <bedrooms>2</bedrooms>
                <contactPhone>88999001122</contactPhone>
              </listing>
              <listing>
                <externalId>xml-2</externalId>
                <title>Kitnet sem telefone</title>
                <priceMonthly>500</priceMonthly>
              </listing>
            </listings>
            """;

        var response = await service.IngestXmlAsync(xml, "imobiliaria.xml");

        Assert.Equal("completed", response.Status);
        Assert.Equal(3, response.TotalItems);
        Assert.Equal(1, response.CreatedItems);
        Assert.Equal(1, response.DuplicateItems);
        Assert.Equal(1, response.FailedItems);

        var listing = Assert.Single(repository.Listings);
        Assert.Equal("xml", listing.SourceType);
        Assert.Equal(FixedUtcNow.UtcDateTime.AddDays(30), listing.ExpiresAt);
    }

    private static IngestionService CreateService(InMemoryIngestionRepository repository)
    {
        return new IngestionService(
            repository,
            new ListingMessageParser(),
            new XmlListingParser(),
            new FixedTimeProvider(FixedUtcNow));
    }
}
