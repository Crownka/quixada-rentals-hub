using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace QuixadaRentals.Api.Security;

public sealed class AdminAuthOptions
{
    public const string SectionName = "AdminAuth";

    public string? ApiKey { get; set; }
}

public enum AdminKeyValidationResult
{
    Valid,
    NotConfigured,
    Missing,
    Invalid
}

/// <summary>
/// Valida o header X-Admin-Key com comparação em tempo constante.
/// Falha fechado: sem chave configurada no servidor, nenhuma requisição é aceita.
/// </summary>
public sealed class AdminKeyValidator
{
    public const string HeaderName = "X-Admin-Key";

    private readonly IOptions<AdminAuthOptions> _options;

    public AdminKeyValidator(IOptions<AdminAuthOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public AdminKeyValidationResult Validate(string? providedKey)
    {
        var configuredKey = _options.Value.ApiKey?.Trim();
        if (string.IsNullOrEmpty(configuredKey))
        {
            return AdminKeyValidationResult.NotConfigured;
        }

        var provided = providedKey?.Trim();
        if (string.IsNullOrEmpty(provided))
        {
            return AdminKeyValidationResult.Missing;
        }

        // Compara hashes de tamanho fixo para não vazar o comprimento da chave nem o ponto da divergência.
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));

        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash)
            ? AdminKeyValidationResult.Valid
            : AdminKeyValidationResult.Invalid;
    }
}
