using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;

namespace Desbravando3dCRM.Infrastructure.Data;

public sealed class SqlMigrationRunner(MariaDbConnectionFactory connectionFactory)
{
    private const string LockName = "desbravando3d_crm_schema_migrations";
    private static readonly Regex MigrationName = new(@"^\d{3}_[a-z0-9_]+\.sql$", RegexOptions.Compiled);

    public async Task<int> ApplyAsync(string directory, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Pasta de migrations não encontrada: {directory}");

        var files = Directory.GetFiles(directory, "*.sql").OrderBy(Path.GetFileName, StringComparer.Ordinal).ToArray();
        if (files.Length == 0 || files.Any(file => !MigrationName.IsMatch(Path.GetFileName(file))))
            throw new InvalidOperationException("A pasta deve conter migrations no formato 001_nome.sql.");

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var acquired = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT GET_LOCK(@Name, 30)", new { Name = LockName }, cancellationToken: cancellationToken));
        if (acquired != 1)
            throw new InvalidOperationException("Não foi possível obter o bloqueio de migrations do banco.");

        try
        {
            await connection.ExecuteAsync(new CommandDefinition("""
                CREATE TABLE IF NOT EXISTS crm_schema_migrations (
                    name VARCHAR(255) NOT NULL PRIMARY KEY,
                    checksum CHAR(64) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    applied_at_utc DATETIME(6) NOT NULL
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """, cancellationToken: cancellationToken));

            var applied = (await connection.QueryAsync<AppliedMigration>(new CommandDefinition(
                "SELECT name AS Name, checksum AS Checksum FROM crm_schema_migrations",
                cancellationToken: cancellationToken))).ToDictionary(row => row.Name, StringComparer.Ordinal);

            var pending = new List<(string Name, string Sql, string Checksum)>();
            foreach (var file in files)
            {
                var name = Path.GetFileName(file);
                var sql = await File.ReadAllTextAsync(file, cancellationToken);
                var checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql))).ToLowerInvariant();
                if (applied.TryGetValue(name, out var existing))
                {
                    if (!string.Equals(existing.Checksum, checksum, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"Migration já aplicada foi alterada: {name}");
                    continue;
                }

                pending.Add((name, sql, checksum));
            }

            if (applied.Keys.Except(files.Select(Path.GetFileName), StringComparer.Ordinal).Any())
                throw new InvalidOperationException("O banco registra uma migration ausente do projeto.");

            foreach (var migration in pending)
            {
                // MariaDB faz commit implícito de DDL. Registrar a versão somente após o SQL terminar.
                await connection.ExecuteAsync(new CommandDefinition(migration.Sql, cancellationToken: cancellationToken));
                await connection.ExecuteAsync(new CommandDefinition(
                    "INSERT INTO crm_schema_migrations (name, checksum, applied_at_utc) VALUES (@Name, @Checksum, UTC_TIMESTAMP(6))",
                    new { migration.Name, migration.Checksum }, cancellationToken: cancellationToken));
                Console.WriteLine($"Migration aplicada: {migration.Name}");
            }

            return pending.Count;
        }
        finally
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT RELEASE_LOCK(@Name)", new { Name = LockName }));
        }
    }

    private sealed class AppliedMigration
    {
        public string Name { get; set; } = string.Empty;
        public string Checksum { get; set; } = string.Empty;
    }
}
