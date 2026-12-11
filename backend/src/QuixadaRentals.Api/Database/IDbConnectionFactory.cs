using System.Data.Common;

namespace QuixadaRentals.Api.Database;

public interface IDbConnectionFactory
{
    bool IsConfigured { get; }

    string? ConfigurationError { get; }

    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
