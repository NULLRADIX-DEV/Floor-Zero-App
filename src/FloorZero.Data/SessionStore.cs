using System.Text.Json;
using Dapper;
using FloorZero.Core.Sessions;
using FloorZero.Core.Text;

namespace FloorZero.Data;

// The only class that writes the state of a session, and only of this device
public sealed class SessionStore(Database db, Guid companyId, Guid deviceId)
{
    private const string Own = "id = @id AND company_id = @companyId AND device_id = @deviceId";

    // False when the company of the settings has no row
    public async Task<bool> CreateAsync(
        Guid id, string deviceName, string model, decimal? maxBudgetUsd, IReadOnlyList<string> pending, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        var company = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM companies WHERE id = @companyId", new { companyId }, cancellationToken: ct));
        if (company == 0)
        {
            return false;
        }

        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO devices (id, company_id, name) VALUES (@deviceId, @companyId, @deviceName)
            ON DUPLICATE KEY UPDATE name = VALUES(name);
            INSERT INTO sessions (id, company_id, device_id, work_folder, state, pending_messages, model, max_budget_usd)
            VALUES (@id, @companyId, @deviceId, '', 'running', @pending, @model, @maxBudgetUsd)
            """, new { id, companyId, deviceId, deviceName, model, maxBudgetUsd, pending = Pack(pending) }, cancellationToken: ct));
        return true;
    }

    public Task SetWorkFolderAsync(Guid id, string workFolder, CancellationToken ct) =>
        ExecuteAsync($"UPDATE sessions SET work_folder = @workFolder WHERE {Own}", new { id, companyId, deviceId, workFolder }, ct);

    // Only for a session that never started
    public Task DeleteAsync(Guid id, CancellationToken ct) =>
        ExecuteAsync($"DELETE FROM sessions WHERE {Own}", new { id, companyId, deviceId }, ct);

    public Task SetClaudeSessionAsync(Guid id, string claudeSessionId, CancellationToken ct) =>
        ExecuteAsync($"UPDATE sessions SET claude_session_id = @claudeSessionId WHERE {Own}", new { id, companyId, deviceId, claudeSessionId }, ct);

    // Pending null keeps what is stored
    public Task EndAsync(Guid id, SessionState state, string? holdReason, IReadOnlyList<string>? pending, CancellationToken ct) =>
        ExecuteAsync($"""
            UPDATE sessions SET state = @state, hold_reason = @holdReason, last_seen_at = UTC_TIMESTAMP(6),
                pending_messages = IF(@keep, pending_messages, @pending)
            WHERE {Own}
            """, new { id, companyId, deviceId, state = Name(state), holdReason, keep = pending is null, pending = Pack(pending) }, ct);

    // Running and parked ones, the running ones first
    public Task<IReadOnlyList<StoredSession>> ListOpenAsync(CancellationToken ct) =>
        ReadAsync("state IN ('running', 'parked') ORDER BY state = 'parked', last_seen_at, id", new { companyId, deviceId }, ct);

    // Null for an unknown id and for a session of another device
    public async Task<StoredSession?> FindAsync(Guid id, CancellationToken ct) =>
        (await ReadAsync("id = @id", new { id, companyId, deviceId }, ct)).SingleOrDefault();

    private async Task<IReadOnlyList<StoredSession>> ReadAsync(string filter, object parameters, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition($"""
            SELECT id AS Id, state AS State, hold_reason AS HoldReason, work_folder AS WorkFolder,
                   claude_session_id AS ClaudeSessionId, pending_messages AS Pending, last_seen_at AS LastSeenAt,
                   model AS Model, max_budget_usd AS MaxBudgetUsd
            FROM sessions
            WHERE company_id = @companyId AND device_id = @deviceId AND {filter}
            """, parameters, cancellationToken: ct));
        return rows.Select(row => new StoredSession(
            row.Id, Enum.Parse<SessionState>(row.State, ignoreCase: true), row.HoldReason, row.WorkFolder, row.ClaudeSessionId,
            Unpack(row.Pending), row.LastSeenAt)
        {
            Model = row.Model,
            MaxBudgetUsd = row.MaxBudgetUsd,
        }).ToList();
    }

    // False when the session changed since it was read
    public async Task<bool> TryClaimAsync(StoredSession seen, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition($"""
            UPDATE sessions SET state = 'running', last_seen_at = UTC_TIMESTAMP(6)
            WHERE {Own} AND state = @state AND last_seen_at = @lastSeenAt
            """, new { id = seen.Id, companyId, deviceId, state = Name(seen.State), lastSeenAt = seen.LastSeenAt },
            cancellationToken: ct)) == 1;
    }

    private static string Name(SessionState state) => state.ToString().ToLowerInvariant();

    // The database never holds a secret
    private static string? Pack(IReadOnlyList<string>? messages) =>
        messages is { Count: > 0 } ? JsonSerializer.Serialize(messages.Select(SecretRedactor.Redact)) : null;

    private static IReadOnlyList<string> Unpack(string? stored) => stored is null ? [] : JsonSerializer.Deserialize<string[]>(stored)!;

    private async Task ExecuteAsync(string sql, object parameters, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));
    }

    private sealed record Row(
        Guid Id, string State, string? HoldReason, string WorkFolder, string? ClaudeSessionId, string? Pending, DateTime LastSeenAt,
        string? Model, decimal? MaxBudgetUsd);
}
