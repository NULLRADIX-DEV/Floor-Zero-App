using Dapper;
using FloorZero.Data;

namespace FloorZero.Tests.Data;

public sealed class DatabaseTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task Event_keeps_guid_utc_time_and_full_detail()
    {
        var ct = TestContext.Current.CancellationToken;
        var uid = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 30, 14, 0, 0, TimeSpan.FromHours(2));
        var detail = string.Concat(Enumerable.Repeat("😀", 65536 / 4));
        await new MigrationRunner(fixture.Database).ApplyAsync(ct);
        await using var connection = await fixture.Database.OpenAsync(ct);

        await connection.ExecuteAsync("""
            INSERT INTO events (uid, company_id, device_id, kind, summary, detail, at)
            VALUES (@uid, @uid, @uid, 'text', 'Größe', @detail, @at)
            """, new { uid, detail, at });

        var stored = await connection.QuerySingleAsync<(Guid Uid, string Hex, string Detail, DateTime At)>(
            "SELECT uid, HEX(uid), detail, at FROM events");
        Assert.Equal((uid, uid.ToString("N").ToUpperInvariant(), detail, at.UtcDateTime), stored);
        Assert.Equal(DateTimeKind.Utc, stored.At.Kind);
    }
}
