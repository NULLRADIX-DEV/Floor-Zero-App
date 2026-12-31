using Dapper;
using FloorZero.Data;

namespace FloorZero.Tests.Support;

public static class CompanySeed
{
    public static async Task<Guid> AddCompanyAsync(Database db, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        await using var connection = await db.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO companies (id, name) VALUES (@id, 'Test')", new { id }, cancellationToken: ct));
        return id;
    }

    public static async Task<Guid> AddSessionAsync(Database db, Guid companyId, CancellationToken ct)
    {
        var deviceId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        await using var connection = await db.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO devices (id, company_id, name) VALUES (@deviceId, @companyId, 'PC');
            INSERT INTO sessions (id, company_id, device_id, work_folder, state) VALUES (@sessionId, @companyId, @deviceId, '/work', 'running')
            """, new { deviceId, sessionId, companyId }, cancellationToken: ct));
        return sessionId;
    }

    public static async Task<Guid> AddApprovalAsync(Database db, Guid companyId, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var sessionId = await AddSessionAsync(db, companyId, ct);
        await using var connection = await db.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO approvals (id, company_id, session_id, call_hash, summary, state)
            VALUES (@id, @companyId, @sessionId, 'hash', 'call', 'used')
            """, new { id, companyId, sessionId }, cancellationToken: ct));
        return id;
    }
}
