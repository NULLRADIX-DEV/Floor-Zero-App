using Dapper;
using FloorZero.Core.Events;
using MySqlConnector;

namespace FloorZero.Data;

public sealed class EventFeed
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);

    private const int StartReach = 1000;

    private const int BatchSize = 500;

    private readonly Database _db;
    private readonly Guid _companyId;
    private readonly Func<MySqlConnection, CancellationToken, Task<DateTime>> _clock;
    private readonly Func<MySqlConnection, Task>? _beforeRows;
    private DeliveryWindow? _window;

    public EventFeed(Database db, Guid companyId)
        : this(db, companyId, DatabaseClock)
    {
    }

    internal EventFeed(Database db, Guid companyId, Func<MySqlConnection, CancellationToken, Task<DateTime>> clock,
        Func<MySqlConnection, Task>? beforeRows = null)
    {
        _db = db;
        _companyId = companyId;
        _clock = clock;
        _beforeRows = beforeRows;
    }

    public async Task<IReadOnlyList<StoredEvent>> ReadNewAsync(CancellationToken ct)
    {
        await using var connection = await _db.OpenAsync(ct);
        var now = await _clock(connection, ct);

        if (_window is null)
        {
            var recent = (await connection.QueryAsync<long>(new CommandDefinition("""
                SELECT id FROM events
                WHERE company_id = @companyId AND id > (SELECT COALESCE(MAX(id), 0) - @reach FROM events WHERE company_id = @companyId)
                """, new { companyId = _companyId, reach = StartReach }, cancellationToken: ct))).ToList();
            var highest = recent.Count == 0 ? 0 : recent.Max();
            _window = new DeliveryWindow(Window, now, Math.Max(0, highest - StartReach), recent);
            return [];
        }

        var ids = await connection.QueryAsync<long>(new CommandDefinition(
            "SELECT id FROM events WHERE company_id = @companyId AND id > @floor ORDER BY id",
            new { companyId = _companyId, floor = _window.Floor }, cancellationToken: ct));
        var rows = await ReadRowsAsync(connection, ids.Where(_window.IsNew), ct);

        // marked only after every batch was read, so a failed query loses nothing
        var fresh = rows.Where(row => _window.TryDeliver(row.Id)).Select(row => row.ToStored()).ToList();
        _window.Advance(now);
        return fresh;
    }

    private async Task<List<EventRow>> ReadRowsAsync(MySqlConnection connection, IEnumerable<long> ids, CancellationToken ct)
    {
        var rows = new List<EventRow>();
        foreach (var batch in ids.Chunk(BatchSize))
        {
            if (_beforeRows is not null) await _beforeRows(connection);
            rows.AddRange(await connection.QueryAsync<EventRow>(new CommandDefinition(
                $"{EventRow.Select()} WHERE company_id = @companyId AND id IN @batch ORDER BY id",
                new { companyId = _companyId, batch }, cancellationToken: ct)));
        }

        return rows;
    }

    internal static Task<DateTime> DatabaseClock(MySqlConnection connection, CancellationToken ct) =>
        connection.ExecuteScalarAsync<DateTime>(new CommandDefinition("SELECT UTC_TIMESTAMP(6)", cancellationToken: ct));
}
