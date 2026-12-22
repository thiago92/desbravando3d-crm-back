using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.History;
using Desbravando3dCRM.Infrastructure.Data;

namespace Desbravando3dCRM.Infrastructure.Repositories;

public sealed class HistoryRepository(MariaDbConnectionFactory connectionFactory)
    : DapperRepository(connectionFactory), IHistoryRepository
{
    // O repositório da operação fornece a mesma transação que grava o registro.
    internal static Task AppendAsync(DbTransaction transaction, User actor, HistoryReference reference,
        string summary, IReadOnlyList<FieldChange> changes, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference.Id);
        var connection = transaction.Connection ?? throw new InvalidOperationException("Transação encerrada.");
        return connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm_logs (empresa_id, area, tipo_referencia, id_referencia, autor_id,
                autor_nome, occurred_at_utc, summary, changes_json)
            VALUES (@CompanyId, @Area, @Type, @Id, @ActorId, @Actor, UTC_TIMESTAMP(6), @Summary, @Changes)
            """, new
            {
                CompanyId = actor.CompanyId.ToString(), Area = HistoryCatalog.AreaFor(reference.Type),
                reference.Type, reference.Id, ActorId = actor.Id.ToString(), Actor = actor.Name,
                Summary = summary, Changes = JsonSerializer.Serialize(changes)
            }, transaction, cancellationToken: cancellationToken));
    }

    public async Task<HistoryPage> ListAsync(Guid companyId, string area, HistoryReference? reference,
        long offset, int pageSize, CancellationToken cancellationToken)
    {
        var filter = " WHERE empresa_id = @CompanyId AND area = @Area";
        if (reference is not null)
            filter += " AND tipo_referencia = @Type AND id_referencia = @Id";

        var parameters = new
        {
            CompanyId = companyId.ToString(), Area = area, Type = reference?.Type, Id = reference?.Id,
            Offset = offset, PageSize = pageSize
        };

        await using var connection = await OpenConnectionAsync(cancellationToken);
        // Contagem e página devem enxergar a mesma versão, mesmo com novos eventos simultâneos.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var total = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM crm_logs" + filter, parameters, transaction, cancellationToken: cancellationToken));

        var rows = await connection.QueryAsync<HistoryRow>(new CommandDefinition("""
            SELECT id AS Id, tipo_referencia AS Type, id_referencia AS ReferenceId,
                   occurred_at_utc AS OccurredAt, autor_nome AS Actor, summary AS Summary, changes_json AS Changes
            FROM crm_logs
            """ + filter + " ORDER BY occurred_at_utc DESC, id DESC LIMIT @PageSize OFFSET @Offset",
            parameters, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);

        return new HistoryPage(rows.Select(row => new HistoryEvent(
            row.Id.ToString(CultureInfo.InvariantCulture), new(row.Type, row.ReferenceId),
            DateTime.SpecifyKind(row.OccurredAt, DateTimeKind.Utc), row.Actor, row.Summary,
            JsonSerializer.Deserialize<FieldChange[]>(row.Changes) ?? [])).ToArray(), total);
    }

    private sealed record HistoryRow(long Id, string Type, string ReferenceId, DateTime OccurredAt,
        string Actor, string Summary, string Changes);
}
