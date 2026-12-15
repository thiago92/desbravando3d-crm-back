using System.Data.Common;
using Desbravando3dCRM.Infrastructure.Data;

namespace Desbravando3dCRM.Infrastructure.Repositories;

public abstract class DapperRepository(MariaDbConnectionFactory connectionFactory)
{
    protected async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = connectionFactory.CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
