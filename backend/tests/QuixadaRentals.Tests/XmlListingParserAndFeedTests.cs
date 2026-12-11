using QuixadaRentals.Api.Models;
using QuixadaRentals.Api.Xml;

namespace QuixadaRentals.Tests;

public class XmlListingParserAndFeedTests
{
    private readonly XmlListingParser _xmlParser = new();
    private readonly XmlFeedGenerator _feedGenerator = new();

    [Fact]
    public void Parse_DeveImportarXmlValidoComMultiplosAnuncios()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <listings>
              <listing>
                <externalId>ext-101</externalId>
                <title>Casa 2 quartos no Centro</title>
                <description>Casa ampla perto da prefeitura.</description>
                <propertyType>casa</propertyType>
                <neighborhood>Centro</neighborhood>
                <priceMonthly>950.00</priceMonthly>
                <bedrooms>2</bedrooms>
                <contactName>Maria</contactName>
                <contactPhone>(88) 99911-2233</contactPhone>
              </listing>
              <listing>
                <externalId>ext-102</externalId>
                <propertyType>kitnet</propertyType>
                <neighborhood>Planalto Universitário</neighborhood>
                <priceMonthly>600,50</priceMonthly>
                <bedrooms>1</bedrooms>
                <contactPhone>99888-7766</contactPhone>
              </listing>
            </listings>
            """;

        var result = _xmlParser.Parse(xml);

        Assert.True(result.IsDocumentValid);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, item => Assert.True(item.IsValid));

        var first = result.Items[0].Listing!;
        Assert.Equal("ext-101", first.ExternalId);
        Assert.Equal(950.00m, first.PriceMonthly);
        Assert.Equal("88999112233", first.ContactPhone);

        var second = result.Items[1].Listing!;
        Assert.Equal(600.50m, second.PriceMonthly);
        Assert.Equal("88998887766", second.ContactPhone);
        Assert.False(string.IsNullOrWhiteSpace(second.Title));
    }

    [Fact]
    public void Parse_DeveRetornarErroDeDocumentoParaXmlMalformado()
    {
        const string malformedXml = """
            <listings>
              <listing>
                <title>Casa sem fechamento
                <priceMonthly>800</priceMonthly>
              </listing>
            </listings>
            """;

        var result = _xmlParser.Parse(malformedXml);

        Assert.False(result.IsDocumentValid);
        Assert.NotNull(result.DocumentError);
        Assert.Contains("XML malformado", result.DocumentError);
    }

    [Fact]
    public void Parse_DeveRetornarErroDeDocumentoParaElementoRaizInvalido()
    {
        const string wrongRootXml = "<anuncios><listing><priceMonthly>700</priceMonthly></listing></anuncios>";

        var result = _xmlParser.Parse(wrongRootXml);

        Assert.False(result.IsDocumentValid);
        Assert.NotNull(result.DocumentError);
        Assert.Contains("<listings>", result.DocumentError);
    }

    [Fact]
    public void Parse_DeveReportarErrosApenasNosItensIncompletos()
    {
        const string xml = """
            <listings>
              <listing>
                <title>Kitnet válida</title>
                <priceMonthly>550</priceMonthly>
                <contactPhone>88999990000</contactPhone>
              </listing>
              <listing>
                <title>Casa sem preço e sem telefone</title>
                <neighborhood>Centro</neighborhood>
              </listing>
            </listings>
            """;

        var result = _xmlParser.Parse(xml);

        Assert.True(result.IsDocumentValid);
        Assert.Equal(2, result.Items.Count);
        Assert.True(result.Items[0].IsValid);
        Assert.False(result.Items[1].IsValid);
        Assert.Contains("preço mensal", result.Items[1].ErrorMessage!);
        Assert.Contains("telefone de contato", result.Items[1].ErrorMessage!);
    }

    [Fact]
    public void FeedGenerator_DeveGerarXmlValidoECompativelComOParser()
    {
        var now = new DateTime(2026, 12, 10, 23, 0, 0, DateTimeKind.Utc);
        var listings = new[]
        {
            new ListingRecord
            {
                Id = Guid.NewGuid(),
                ExternalId = "feed-01",
                SourceType = "whatsapp",
                Title = "Casa com 2 quartos no Centro",
                Description = "Casa reformada.",
                PropertyType = "casa",
                Neighborhood = "Centro",
                PriceMonthly = 1100.00m,
                Bedrooms = 2,
                ContactPhone = "88999110022",
                Status = "active",
                ExpiresAt = now.AddDays(30),
                CreatedAt = now
            }
        };

        var xml = _feedGenerator.Generate(listings, new DateTimeOffset(now, TimeSpan.Zero));
        var parsedBack = _xmlParser.Parse(xml);

        Assert.Contains("<?xml version=\"1.0\" encoding=\"utf-8\"?>", xml);
        Assert.True(parsedBack.IsDocumentValid);
        Assert.Single(parsedBack.Items);
        Assert.True(parsedBack.Items[0].IsValid);
        Assert.Equal(1100.00m, parsedBack.Items[0].Listing!.PriceMonthly);
        Assert.Equal("88999110022", parsedBack.Items[0].Listing!.ContactPhone);
    }
}
