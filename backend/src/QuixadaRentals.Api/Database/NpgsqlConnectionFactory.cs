using System.Data.Common;
using Npgsql;

namespace QuixadaRentals.Api.Database;

public sealed class NpgsqlConnectionFactory : IDbConnectionFactory, IDisposable, IAsyncDisposable
{
    private readonly NpgsqlDataSource? _dataSource;

    public bool IsConfigured => _dataSource is not null;

    public string? ConfigurationError { get; }

    public NpgsqlConnectionFactory(
        IConfiguration configuration,
        ILogger<NpgsqlConnectionFactory> logger)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        try
        {
            var rawConnectionString = DatabaseConnectionStringParser.ResolveRawConnectionString(configuration);
            var normalizedConnectionString = DatabaseConnectionStringParser.BuildNpgsqlConnectionString(rawConnectionString);
            _dataSource = NpgsqlDataSource.Create(normalizedConnectionString);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ConfigurationError = ex.Message;
            logger.LogWarning(
                "Banco de dados não configurado corretamente na inicialização: {Mensagem}",
                ex.Message);
        }
    }

    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_dataSource is null)
        {
            throw new InvalidOperationException(
                ConfigurationError ?? "A conexão com o banco de dados não está configurada.");
        }

        return await _dataSource.OpenConnectionAsync(cancellationToken);
    }

    public void Dispose()
    {
        _dataSource?.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        return _dataSource is not null
            ? _dataSource.DisposeAsync()
            : ValueTask.CompletedTask;
    }
}
