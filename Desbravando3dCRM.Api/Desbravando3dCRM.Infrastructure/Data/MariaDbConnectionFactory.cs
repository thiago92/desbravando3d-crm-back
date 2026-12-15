using System.Data.Common;
using MySqlConnector;

namespace Desbravando3dCRM.Infrastructure.Data;

public sealed class MariaDbConnectionFactory
{
    private readonly string _connectionString;

    public MariaDbConnectionFactory(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var options = new MySqlConnectionStringBuilder(connectionString)
        {
            // IDs CHAR(36) são mapeados explicitamente como texto nos repositórios.
            GuidFormat = MySqlGuidFormat.None
        };
        _connectionString = options.ConnectionString;
    }

    public DbConnection CreateConnection() => new MySqlConnection(_connectionString);
}
