using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace QuixadaRentals.Api.Database;

public static class DatabaseConnectionStringParser
{
    public const string DefaultConnectionName = "DefaultConnection";

    public static string? ResolveRawConnectionString(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var fromConnectionStrings = configuration.GetConnectionString(DefaultConnectionName);
        if (!string.IsNullOrWhiteSpace(fromConnectionStrings))
        {
            return fromConnectionStrings.Trim();
        }

        var fromDatabaseUrl = configuration["DATABASE_URL"];
        if (!string.IsNullOrWhiteSpace(fromDatabaseUrl))
        {
            return fromDatabaseUrl.Trim();
        }

        return null;
    }

    public static NpgsqlConnectionStringBuilder Parse(string? rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException(
                "A string de conexão com o banco de dados não foi configurada. " +
                "Defina 'ConnectionStrings:DefaultConnection' em appsettings.Development.json ou na variável de ambiente correspondente.");
        }

        var trimmed = rawConnectionString.Trim();

        if (IsPostgresUri(trimmed))
        {
            return ParseFromUri(trimmed);
        }

        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Esquema de URI inválido para PostgreSQL. Utilize 'postgresql://' ou 'postgres://'.",
                nameof(rawConnectionString));
        }

        return ParseFromKeyValue(trimmed);
    }

    public static string BuildNpgsqlConnectionString(string? rawConnectionString)
    {
        return Parse(rawConnectionString).ConnectionString;
    }

    private static bool IsPostgresUri(string value)
    {
        return value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase);
    }

    private static NpgsqlConnectionStringBuilder ParseFromUri(string uriString)
    {
        if (!Uri.TryCreate(uriString, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException(
                "A URI de conexão com o PostgreSQL está malformada.",
                nameof(uriString));
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new ArgumentException(
                "O host do banco de dados não foi informado na URI de conexão.",
                nameof(uriString));
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new ArgumentException(
                "O nome do banco de dados não foi informado na URI de conexão.",
                nameof(uriString));
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = database
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var colonIndex = uri.UserInfo.IndexOf(':');
            if (colonIndex >= 0)
            {
                var username = Uri.UnescapeDataString(uri.UserInfo[..colonIndex]);
                var password = Uri.UnescapeDataString(uri.UserInfo[(colonIndex + 1)..]);

                if (!string.IsNullOrEmpty(username))
                {
                    builder.Username = username;
                }

                if (!string.IsNullOrEmpty(password))
                {
                    builder.Password = password;
                }
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        var sslModeSpecified = false;

        if (!string.IsNullOrEmpty(uri.Query))
        {
            var queryParams = QueryHelpers.ParseQuery(uri.Query);
            foreach (var pair in queryParams)
            {
                var key = pair.Key.Trim().ToLowerInvariant();
                var value = pair.Value.ToString().Trim();

                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }

                switch (key)
                {
                    case "sslmode":
                        builder.SslMode = ParseSslMode(value);
                        sslModeSpecified = true;
                        break;
                    case "channel_binding":
                        builder.ChannelBinding = ParseChannelBinding(value);
                        break;
                    case "connect_timeout":
                    case "timeout":
                        if (!int.TryParse(value, out var timeout) || timeout < 0)
                        {
                            throw new ArgumentException(
                                $"Valor inválido para '{pair.Key}' na URI de conexão.",
                                nameof(uriString));
                        }
                        builder.Timeout = timeout;
                        break;
                    case "command_timeout":
                        if (!int.TryParse(value, out var commandTimeout) || commandTimeout < 0)
                        {
                            throw new ArgumentException(
                                $"Valor inválido para '{pair.Key}' na URI de conexão.",
                                nameof(uriString));
                        }
                        builder.CommandTimeout = commandTimeout;
                        break;
                    case "application_name":
                        builder.ApplicationName = value;
                        break;
                    case "pooling":
                        if (!bool.TryParse(value, out var pooling))
                        {
                            throw new ArgumentException(
                                $"Valor inválido para '{pair.Key}' na URI de conexão.",
                                nameof(uriString));
                        }
                        builder.Pooling = pooling;
                        break;
                    case "search_path":
                        builder.SearchPath = value;
                        break;
                    case "options":
                        builder.Options = value;
                        break;
                }
            }
        }

        if (!sslModeSpecified)
        {
            builder.SslMode = SslMode.Require;
        }

        return builder;
    }

    private static NpgsqlConnectionStringBuilder ParseFromKeyValue(string connectionString)
    {
        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            throw new ArgumentException(
                "A string de conexão chave-valor com o PostgreSQL está malformada ou contém parâmetros inválidos.",
                nameof(connectionString),
                ex);
        }

        if (string.IsNullOrWhiteSpace(builder.Host))
        {
            throw new ArgumentException(
                "O parâmetro 'Host' é obrigatório na string de conexão com o PostgreSQL.",
                nameof(connectionString));
        }

        if (string.IsNullOrWhiteSpace(builder.Database))
        {
            throw new ArgumentException(
                "O parâmetro 'Database' é obrigatório na string de conexão com o PostgreSQL.",
                nameof(connectionString));
        }

        if (!HasExplicitKey(connectionString, "sslmode", "ssl mode"))
        {
            builder.SslMode = SslMode.Require;
        }

        return builder;
    }

    private static bool HasExplicitKey(string keyValueConnectionString, params string[] expectedKeys)
    {
        var segments = keyValueConnectionString.Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            var equalsIndex = segment.IndexOf('=');
            if (equalsIndex <= 0)
            {
                continue;
            }

            var key = segment[..equalsIndex].Trim();
            foreach (var expected in expectedKeys)
            {
                if (key.Equals(expected, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static SslMode ParseSslMode(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "disable" => SslMode.Disable,
            "allow" => SslMode.Allow,
            "prefer" => SslMode.Prefer,
            "require" => SslMode.Require,
            "verify-ca" or "verifyca" => SslMode.VerifyCA,
            "verify-full" or "verifyfull" => SslMode.VerifyFull,
            _ => throw new ArgumentException(
                $"Valor de 'sslmode' inválido na string de conexão: '{value}'.")
        };
    }

    private static ChannelBinding ParseChannelBinding(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "disable" => ChannelBinding.Disable,
            "prefer" => ChannelBinding.Prefer,
            "require" => ChannelBinding.Require,
            _ => throw new ArgumentException(
                $"Valor de 'channel_binding' inválido na string de conexão: '{value}'.")
        };
    }
}
