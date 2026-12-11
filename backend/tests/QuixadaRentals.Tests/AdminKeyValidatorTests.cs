using Microsoft.Extensions.Options;
using QuixadaRentals.Api.Security;

namespace QuixadaRentals.Tests;

public class AdminKeyValidatorTests
{
    private static AdminKeyValidator CreateValidator(string? configuredKey)
    {
        return new AdminKeyValidator(Options.Create(new AdminAuthOptions { ApiKey = configuredKey }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_SemChaveConfiguradaDeveFalharFechado(string? configuredKey)
    {
        var validator = CreateValidator(configuredKey);

        // Mesmo enviando uma chave "qualquer", nada é aceito sem configuração no servidor.
        Assert.Equal(AdminKeyValidationResult.NotConfigured, validator.Validate("qualquer-coisa"));
        Assert.Equal(AdminKeyValidationResult.NotConfigured, validator.Validate(null));
        Assert.Equal(AdminKeyValidationResult.NotConfigured, validator.Validate(configuredKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_SemHeaderDeveRetornarMissing(string? provided)
    {
        var validator = CreateValidator("segredo-123");

        Assert.Equal(AdminKeyValidationResult.Missing, validator.Validate(provided));
    }

    [Theory]
    [InlineData("segredo-124")]
    [InlineData("SEGREDO-123")]
    [InlineData("segredo")]
    [InlineData("segredo-123-extra")]
    public void Validate_ComChaveErradaDeveRetornarInvalid(string provided)
    {
        var validator = CreateValidator("segredo-123");

        Assert.Equal(AdminKeyValidationResult.Invalid, validator.Validate(provided));
    }

    [Theory]
    [InlineData("segredo-123")]
    [InlineData("  segredo-123  ")]
    public void Validate_ComChaveCorretaDeveRetornarValid(string provided)
    {
        var validator = CreateValidator("segredo-123");

        Assert.Equal(AdminKeyValidationResult.Valid, validator.Validate(provided));
    }

    [Fact]
    public void Validate_DeveIgnorarEspacosNasPontasDaChaveConfigurada()
    {
        var validator = CreateValidator("  segredo-123  ");

        Assert.Equal(AdminKeyValidationResult.Valid, validator.Validate("segredo-123"));
    }
}
