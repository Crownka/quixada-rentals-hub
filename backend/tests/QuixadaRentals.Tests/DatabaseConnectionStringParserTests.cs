using Microsoft.Extensions.Configuration;
using Npgsql;
using QuixadaRentals.Api.Database;

namespace QuixadaRentals.Tests;

public class DatabaseConnectionStringParserTests
{
    [Fact]
    public void Parse_DeveConverterUriPostgresqlDoNeonComSucesso()
    {
        const string uri =
            "postgresql://neondb_owner:S%40nha%23Forte@ep-calm-pond.us-east-2.aws.neon.tech/quixada_rentals?sslmode=require&channel_binding=require&connect_timeout=15";

        var builder = DatabaseConnectionStringParser.Parse(uri);

        Assert.Equal("ep-calm-pond.us-east-2.aws.neon.tech", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("quixada_rentals", builder.Database);
        Assert.Equal("neondb_owner", builder.Username);
        Assert.Equal("S@nha#Forte", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
        Assert.Equal(ChannelBinding.Require, builder.ChannelBinding);
        Assert.Equal(15, builder.Timeout);
    }

    [Fact]
    public void Parse_DeveConverterUriPostgresComPortaCustomizadaEAplicarSslPadrao()
    {
        const string uri = "postgres://app_user:segredo@db.exemplo.neon.tech:6543/alugueis";

        var builder = DatabaseConnectionStringParser.Parse(uri);

        Assert.Equal("db.exemplo.neon.tech", builder.Host);
        Assert.Equal(6543, builder.Port);
        Assert.Equal("alugueis", builder.Database);
        Assert.Equal("app_user", builder.Username);
        Assert.Equal("segredo", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Fact]
    public void Parse_DeveAceitarFormatoChaveValorEAplicarSslPadrao()
    {
        const string keyValue =
            "Host=ep-demo.neon.tech;Port=5432;Database=quixada_rentals;Username=neondb_owner;Password=segredo";

        var builder = DatabaseConnectionStringParser.Parse(keyValue);

        Assert.Equal("ep-demo.neon.tech", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("quixada_rentals", builder.Database);
        Assert.Equal("neondb_owner", builder.Username);
        Assert.Equal("segredo", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Fact]
    public void Parse_DeveRespeitarSslModeExplicitoEmFormatoChaveValor()
    {
        const string keyValue =
            "Host=ep-demo.neon.tech;Database=quixada_rentals;Username=neondb_owner;Password=segredo;Ssl Mode=VerifyFull";

        var builder = DatabaseConnectionStringParser.Parse(keyValue);

        Assert.Equal(SslMode.VerifyFull, builder.SslMode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_DeveLancarErroEmPortuguesQuandoConnectionStringAusente(string? raw)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DatabaseConnectionStringParser.Parse(raw));

        Assert.Contains("não foi configurada", exception.Message);
    }

    [Fact]
    public void Parse_DeveLancarErroQuandoEsquemaUriInvalido()
    {
        const string invalidScheme = "mysql://user:pass@host.exemplo.com/quixada_rentals";

        var exception = Assert.Throws<ArgumentException>(
            () => DatabaseConnectionStringParser.Parse(invalidScheme));

        Assert.Contains("postgresql://", exception.Message);
    }

    [Fact]
    public void Parse_DeveLancarErroQuandoUriNaoInformarBancoDeDados()
    {
        const string missingDb = "postgresql://user:pass@ep-demo.neon.tech/";

        var exception = Assert.Throws<ArgumentException>(
            () => DatabaseConnectionStringParser.Parse(missingDb));

        Assert.Contains("banco de dados", exception.Message);
    }

    [Theory]
    [InlineData("Database=quixada_rentals;Username=user;Password=pass", "Host")]
    [InlineData("Host=ep-demo.neon.tech;Username=user;Password=pass", "Database")]
    public void Parse_DeveLancarErroQuandoChaveValorSemParametroObrigatorio(
        string connectionString,
        string expectedParam)
    {
        var exception = Assert.Throws<ArgumentException>(
            () => DatabaseConnectionStringParser.Parse(connectionString));

        Assert.Contains(expectedParam, exception.Message);
    }

    [Fact]
    public void ResolveRawConnectionString_DevePriorizarDefaultConnectionEUsarFallbackDatabaseUrl()
    {
        var configComDefault = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=primary.neon.tech;Database=db1",
                ["DATABASE_URL"] = "postgresql://user:pass@fallback.neon.tech/db2"
            })
            .Build();

        var configApenasFallback = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "postgresql://user:pass@fallback.neon.tech/db2"
            })
            .Build();

        Assert.Equal(
            "Host=primary.neon.tech;Database=db1",
            DatabaseConnectionStringParser.ResolveRawConnectionString(configComDefault));
        Assert.Equal(
            "postgresql://user:pass@fallback.neon.tech/db2",
            DatabaseConnectionStringParser.ResolveRawConnectionString(configApenasFallback));
    }
}
