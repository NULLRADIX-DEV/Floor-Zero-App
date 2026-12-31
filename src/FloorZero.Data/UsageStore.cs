using Dapper;

namespace FloorZero.Data;

// The rows come from the event store
public sealed class UsageStore(Database db, Guid companyId)
{
    public async Task<decimal> TotalAsync(Guid sessionId, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        return await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
            "SELECT COALESCE(SUM(cost_usd), 0) FROM `usage` WHERE company_id = @companyId AND session_id = @sessionId",
            new { companyId, sessionId }, cancellationToken: ct));
    }
}
