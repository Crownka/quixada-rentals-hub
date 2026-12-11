using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace QuixadaRentals.Tests;

/// <summary>
/// Testes de integração em memória (TestServer) das rotas protegidas por X-Admin-Key.
/// Nenhum teste abre conexão com o banco: as requisições são barradas pela chave
/// ou respondem 503 porque a string de conexão fica vazia.
/// </summary>
public class AdminAuthIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string AdminKey = "chave-de-teste-123";

    private readonly WebApplicationFactory<Program> _factory;

    public AdminAuthIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClient(string? configuredKey = AdminKey)
    {
        return _factory
            .WithWebHostBuilder(builder =>
            {
                // "Testing" evita carregar o appsettings.Development.json real (Neon, chave, job habilitado).
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["AdminAuth:ApiKey"] = configuredKey ?? string.Empty,
                        ["ConnectionStrings:DefaultConnection"] = string.Empty,
                        ["ExpirationJob:Enabled"] = "false"
                    });
                });
            })
            .CreateClient();
    }

    private static HttpRequestMessage BuildRequest(string method, string path, string? adminKey = null, string? body = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);

        if (adminKey is not null)
        {
            request.Headers.Add("X-Admin-Key", adminKey);
        }

        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));
        }

        return request;
    }

    [Theory]
    [InlineData("GET", "/api/logs")]
    [InlineData("GET", "/api/jobs/runs")]
    [InlineData("POST", "/api/jobs/expire-listings")]
    [InlineData("POST", "/api/ingest/text")]
    [InlineData("POST", "/api/ingest/xml")]
    [InlineData("POST", "/api/ingest/whatsapp-export")]
    [InlineData("POST", "/api/webhooks/whatsapp")]
    public async Task RotasAdministrativas_SemChave_DevemRetornar401EmPortugues(string method, string path)
    {
        using var client = CreateClient();

        var response = await client.SendAsync(BuildRequest(method, path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("X-Admin-Key", body);
        Assert.Contains("Acesso não autorizado", body);
    }

    [Theory]
    [InlineData("GET", "/api/logs")]
    [InlineData("POST", "/api/webhooks/whatsapp")]
    [InlineData("POST", "/api/ingest/whatsapp-export")]
    public async Task RotasAdministrativas_ComChaveErrada_DevemRetornar401(string method, string path)
    {
        using var client = CreateClient();

        var response = await client.SendAsync(BuildRequest(method, path, adminKey: "chave-errada"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("inválida", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RotasAdministrativas_ComChaveCorreta_DevemPassarPelaAutenticacao()
    {
        using var client = CreateClient();

        var response = await client.SendAsync(BuildRequest("GET", "/api/logs", AdminKey));

        // Passou pela chave; sem string de conexão configurada o endpoint responde 503 do banco.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("string de conexão", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task RotasAdministrativas_SemChaveConfiguradaNoServidor_DevemFalharFechadoComErro503(string? configuredKey)
    {
        using var client = CreateClient(configuredKey);

        var semHeader = await client.SendAsync(BuildRequest("GET", "/api/logs"));
        var comHeader = await client.SendAsync(BuildRequest("GET", "/api/logs", "qualquer-chave"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, semHeader.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, comHeader.StatusCode);
        Assert.Contains("não está configurada", await comHeader.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/listings")]
    [InlineData("/api/listings?q=kitnet%20centro")]
    [InlineData("/api/listings/feed.xml")]
    public async Task RotasPublicas_NaoDevemExigirChave(string path)
    {
        using var client = CreateClient();

        var response = await client.SendAsync(BuildRequest("GET", path));

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Listings_ComQueryMuitoLongaDeveRetornar400()
    {
        using var client = CreateClient();

        var response = await client.SendAsync(BuildRequest("GET", $"/api/listings?q={new string('a', 201)}"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("200 caracteres", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Webhook_ComChaveECondicaoDeProcuraDeveResponder200SemTocarNoBanco()
    {
        using var client = CreateClient();
        const string payload = """{ "text": "Procuro casa no Centro, zap 88999991234", "senderPhone": "5588999991234" }""";

        var response = await client.SendAsync(BuildRequest("POST", "/api/webhooks/whatsapp", AdminKey, payload));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"ignored\"", body);
        Assert.Contains("\"ignoredItems\":1", body);
    }

    [Fact]
    public async Task Webhook_ComEventoDiferenteDeMessagesUpsertDeveSerIgnoradoComSucesso()
    {
        using var client = CreateClient();
        const string payload = """{ "event": "connection.update", "data": { "state": "open" } }""";

        var response = await client.SendAsync(BuildRequest("POST", "/api/webhooks/whatsapp", AdminKey, payload));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"ignored\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Webhook_ComJsonInvalidoDeveRetornar400()
    {
        using var client = CreateClient();

        var response = await client.SendAsync(
            BuildRequest("POST", "/api/webhooks/whatsapp", AdminKey, "{ isto não é json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ExportDeWhatsApp_SemFormatoReconhecidoDeveRetornar400()
    {
        using var client = CreateClient();
        var request = BuildRequest("POST", "/api/ingest/whatsapp-export", AdminKey);
        request.Content = new StringContent("texto solto sem cabeçalho", Encoding.UTF8, "text/plain");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Nenhuma mensagem no formato de exportação", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cors_DevePermitirOHeaderXAdminKeyNoPreflight()
    {
        using var client = CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/ingest/text");
        request.Headers.Add("Origin", "http://localhost:3000");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "x-admin-key,content-type");

        var response = await client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Equal("http://localhost:3000", origins.Single());

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Headers", out var allowedHeaders));
        Assert.Contains("x-admin-key", string.Join(",", allowedHeaders), StringComparison.OrdinalIgnoreCase);
    }
}
