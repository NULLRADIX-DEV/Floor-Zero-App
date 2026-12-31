using Dapper;
using FloorZero.Core.Guarding;
using MySqlConnector;

namespace FloorZero.Data;

public sealed class StandingApprovals(Database db, Guid companyId)
{
    public async Task<IReadOnlyList<StandingApproval>> ListAsync(CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        var rows = await connection.QueryAsync<(Guid Id, string Kind, string? ContentHash, DateTime CreatedAt)>(new CommandDefinition("""
            SELECT id, kind, content_hash, created_at FROM standing_approvals
            WHERE company_id = @companyId
            ORDER BY kind
            """, new { companyId }, cancellationToken: ct));
        return rows.Select(row => new StandingApproval(row.Id, new StandingKind(row.Kind, row.ContentHash),
            new DateTimeOffset(row.CreatedAt, TimeSpan.Zero))).ToList();
    }

    public async Task<bool> RevokeAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM standing_approvals WHERE id = @id AND company_id = @companyId",
            new { id, companyId }, cancellationToken: ct)) == 1;
    }

    internal async Task<IReadOnlyList<StandingKind>> FindAsync(MySqlConnection connection, MySqlTransaction? transaction,
        IReadOnlyList<string> names, CancellationToken ct)
    {
        if (names.Count == 0) return [];

        var rows = await connection.QueryAsync<(string Kind, string? ContentHash)>(new CommandDefinition(
            "SELECT kind, content_hash FROM standing_approvals WHERE company_id = @companyId AND kind IN @names",
            new { companyId, names }, transaction, cancellationToken: ct));
        return rows.Select(row => new StandingKind(row.Kind, row.ContentHash)).ToList();
    }

    internal async Task AddAsync(MySqlTransaction transaction, IReadOnlyList<StandingKind> kinds, Guid approvalId, CancellationToken ct)
    {
        foreach (var kind in kinds.OrderBy(kind => kind.Name, StringComparer.Ordinal))
        {
            await transaction.Connection!.ExecuteAsync(new CommandDefinition("""
                INSERT INTO standing_approvals (id, company_id, kind, content_hash, approval_id)
                VALUES (@id, @companyId, @Name, @ContentHash, @approvalId)
                ON DUPLICATE KEY UPDATE content_hash = VALUES(content_hash), approval_id = VALUES(approval_id), created_at = UTC_TIMESTAMP(6)
                """, new { id = Guid.NewGuid(), companyId, kind.Name, kind.ContentHash, approvalId }, transaction, cancellationToken: ct));
        }
    }
}
