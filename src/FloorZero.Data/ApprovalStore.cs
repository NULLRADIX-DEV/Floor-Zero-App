using System.Text.Json;
using Dapper;
using FloorZero.Core.Guarding;
using FloorZero.Core.Text;
using MySqlConnector;

namespace FloorZero.Data;

public sealed class ApprovalStore(Database db, Guid companyId) : IApprovals
{
    private const int HashLength = 64;

    private readonly StandingApprovals _standing = new(db, companyId);

    public async Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct)
    {
        var hash = NormalizeHash(callHash);
        await using var connection = await db.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        // One lock per session keeps two callers from both creating or using a request
        var locked = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT id FROM sessions WHERE id = @sessionId AND company_id = @companyId FOR UPDATE",
            new { sessionId, companyId }, transaction, cancellationToken: ct));
        if (locked is null) throw new InvalidOperationException($"Session {sessionId} does not exist for this company.");

        var answer = await AnswerAsync(connection, transaction, sessionId, hash, summary, kinds, ct);
        // A cancelled commit may have been written already, so it is never cancelled
        ct.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None);
        return answer;
    }

    // Returns the session that asked. A grant of kinds makes them standing
    public async Task<Guid> DecideAsync(Guid approvalId, bool granted, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var open = await connection.QuerySingleOrDefaultAsync<(Guid SessionId, string? Kinds)?>(new CommandDefinition("""
            SELECT session_id, kinds FROM approvals
            WHERE id = @approvalId AND company_id = @companyId AND state = 'open' FOR UPDATE
            """, new { approvalId, companyId }, transaction, cancellationToken: ct));
        if (open is not { } request) throw new InvalidOperationException($"Approval {approvalId} is not open.");

        var kinds = Kinds(request.Kinds);
        var standing = granted && kinds.Count > 0;
        if (standing) await _standing.AddAsync(transaction, kinds, approvalId, ct);
        // The decision is news, also when the session heard of a covered request before
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE approvals SET state = @state, decided_at = UTC_TIMESTAMP(6), told_at = NULL,
                used_at = IF(@standing, UTC_TIMESTAMP(6), NULL)
            WHERE id = @approvalId AND company_id = @companyId
            """, new { approvalId, companyId, standing, state = standing ? "used" : granted ? "granted" : "refused" },
            transaction, cancellationToken: ct));
        await transaction.CommitAsync(ct);
        return request.SessionId;
    }

    public async Task<bool> HasOpenAsync(Guid sessionId, CancellationToken ct) =>
        (await ListOpenAsync(ct)).Any(open => open.SessionId == sessionId);

    // Decisions the session has not read yet
    public async Task<IReadOnlyList<DecidedApproval>> ListUntoldAsync(Guid sessionId, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        var rows = (await connection.QueryAsync<(Guid Id, string State, string Summary, string? Kinds)>(new CommandDefinition("""
            SELECT id, state, summary, kinds FROM approvals
            WHERE company_id = @companyId AND session_id = @sessionId AND told_at IS NULL
                AND (state IN ('open', 'granted', 'refused') OR state = 'used' AND kinds IS NOT NULL)
            ORDER BY decided_at, id
            """, new { companyId, sessionId }, cancellationToken: ct))).ToList();

        // An open request whose kinds all stand by now is as good as granted
        var waiting = rows.Where(row => row.State == "open").ToList();
        var standing = await FindAsync(connection, null, waiting.SelectMany(row => Kinds(row.Kinds)), ct);
        return rows.Where(row => row.State != "open" || Covered(Kinds(row.Kinds), standing))
            .Select(row => new DecidedApproval(row.Id, row.State != "refused", row.Summary))
            .ToList();
    }

    public async Task MarkToldAsync(Guid approvalId, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE approvals SET told_at = UTC_TIMESTAMP(6) WHERE id = @approvalId AND company_id = @companyId",
            new { approvalId, companyId }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<OpenApproval>> ListOpenAsync(CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        var rows = (await connection.QueryAsync<(Guid Id, Guid SessionId, string Summary, DateTime CreatedAt, string? Kinds)>(new CommandDefinition("""
            SELECT a.id, a.session_id, a.summary, a.created_at, a.kinds FROM approvals a
            JOIN sessions s ON s.id = a.session_id
            WHERE a.company_id = @companyId AND a.state = 'open' AND s.state <> 'ended'
            ORDER BY a.created_at, a.id
            """, new { companyId }, cancellationToken: ct))).Select(row => (Row: row, Kinds: Kinds(row.Kinds))).ToList();

        var standing = await FindAsync(connection, null, rows.SelectMany(row => row.Kinds), ct);
        var withFiles = rows.Where(row => row.Kinds.Any(IsFile)).Select(row => row.Row.CreatedAt).ToList();
        var later = withFiles.Count == 0 ? [] : await RequestsAfterAsync(connection, withFiles.Min(), ct);
        return rows.Where(row => !Covered(row.Kinds, standing) && !Outdated(row.Row.CreatedAt, row.Kinds, later))
            .Select(row => new OpenApproval(row.Row.Id, row.Row.SessionId, row.Row.Summary,
                new DateTimeOffset(row.Row.CreatedAt, TimeSpan.Zero),
                row.Kinds.Select(kind => new RequestedKind(kind, standing.Any(s => s.Name == kind.Name && s != kind))).ToList()))
            .ToList();
    }

    private async Task<ApprovalAnswer> AnswerAsync(MySqlConnection connection, MySqlTransaction transaction,
        Guid sessionId, string hash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct)
    {
        var existing = (await connection.QueryAsync<(Guid Id, string State)>(new CommandDefinition("""
            SELECT id, state FROM approvals
            WHERE company_id = @companyId AND session_id = @sessionId AND call_hash = @hash AND state <> 'used'
            """, new { companyId, sessionId, hash }, transaction, cancellationToken: ct))).ToList();

        if (existing.Any(row => row.State == "refused")) return ApprovalAnswer.Refused;

        foreach (var granted in existing.Where(row => row.State == "granted"))
        {
            if (await UseAsync(connection, transaction, granted.Id, ct)) return ApprovalAnswer.Granted;
        }

        if (kinds.Count > 0 && Covered(kinds, await FindAsync(connection, transaction, kinds, ct))) return ApprovalAnswer.Granted;

        if (existing.FirstOrDefault(row => row.State == "open") is { State: not null } open)
        {
            // Its content is the current one again, so it counts as the newest request for the file
            if (kinds.Any(IsFile))
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE approvals SET created_at = UTC_TIMESTAMP(6) WHERE id = @Id AND company_id = @companyId",
                    new { open.Id, companyId }, transaction, cancellationToken: ct));
            return ApprovalAnswer.Open;
        }

        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO approvals (id, company_id, session_id, call_hash, summary, kinds, state)
            VALUES (@id, @companyId, @sessionId, @hash, @summary, @kinds, 'open')
            """, new
        {
            id = Guid.NewGuid(),
            companyId,
            sessionId,
            hash,
            summary = EventText.Clean(summary),
            kinds = kinds.Count == 0 ? null : JsonSerializer.Serialize(kinds),
        }, transaction, cancellationToken: ct));
        return ApprovalAnswer.Open;
    }

    private async Task<List<(DateTime CreatedAt, IReadOnlyList<StandingKind> Kinds)>> RequestsAfterAsync(
        MySqlConnection connection, DateTime after, CancellationToken ct) =>
        (await connection.QueryAsync<(DateTime CreatedAt, string Kinds)>(new CommandDefinition(
            "SELECT created_at, kinds FROM approvals WHERE company_id = @companyId AND kinds IS NOT NULL AND created_at > @after",
            new { companyId, after }, cancellationToken: ct))).Select(row => (row.CreatedAt, Kinds(row.Kinds))).ToList();

    private static bool IsFile(StandingKind kind) => kind.ContentHash is not null;

    // A newer request holds other content for one of its files
    private static bool Outdated(DateTime createdAt, IReadOnlyList<StandingKind> kinds,
        IReadOnlyList<(DateTime CreatedAt, IReadOnlyList<StandingKind> Kinds)> later) =>
        kinds.Where(IsFile).Any(kind => later.Any(request => request.CreatedAt > createdAt
            && request.Kinds.Any(other => IsFile(other) && other.Name == kind.Name && other != kind)));

    private Task<IReadOnlyList<StandingKind>> FindAsync(MySqlConnection connection, MySqlTransaction? transaction,
        IEnumerable<StandingKind> kinds, CancellationToken ct) =>
        _standing.FindAsync(connection, transaction, kinds.Select(kind => kind.Name).Distinct().ToList(), ct);

    private static IReadOnlyList<StandingKind> Kinds(string? json) =>
        json is null ? [] : JsonSerializer.Deserialize<List<StandingKind>>(json)!;

    private static bool Covered(IReadOnlyList<StandingKind> kinds, IReadOnlyList<StandingKind> standing) =>
        kinds.Count > 0 && !kinds.Except(standing).Any();

    private async Task<bool> UseAsync(MySqlConnection connection, MySqlTransaction transaction, Guid approvalId, CancellationToken ct) =>
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE approvals SET state = 'used', used_at = UTC_TIMESTAMP(6)
            WHERE id = @approvalId AND company_id = @companyId AND state = 'granted'
            """, new { approvalId, companyId }, transaction, cancellationToken: ct)) == 1;

    private static string NormalizeHash(string callHash)
    {
        if (callHash.Length != HashLength || !callHash.All(char.IsAsciiHexDigit))
        {
            throw new ArgumentException("The call hash must be 64 hex characters.", nameof(callHash));
        }

        return callHash.ToLowerInvariant();
    }
}
