using Dapper;
using FloorZero.Core.Events;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventFeedTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const int LargeDetail = 30_000;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IEnumerable<Guid> Uids(IEnumerable<StoredEvent> events) => events.Select(stored => stored.Event.Uid);

    [Fact]
    public async Task First_call_starts_at_the_end_of_the_table()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        await new EventStore(db).AppendAsync([EventSamples.Create(company), EventSamples.Create(company)], Ct);
        var feed = new EventFeed(db, company);

        Assert.Empty(await feed.ReadNewAsync(Ct));

        var fresh = EventSamples.Create(company);
        await new EventStore(db).AppendAsync([fresh], Ct);
        Assert.Equal([fresh.Uid], Uids(await feed.ReadNewAsync(Ct)));
    }

    [Fact]
    public async Task Event_is_delivered_once()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var events = new[] { EventSamples.Create(company), EventSamples.Create(company) };
        await new EventStore(db).AppendAsync(events, Ct);

        var first = await feed.ReadNewAsync(Ct);
        var second = await feed.ReadNewAsync(Ct);

        Assert.Equal(events.Select(e => e.Uid), Uids(first));
        Assert.True(first[0].Id < first[1].Id);
        Assert.Empty(second);
    }

    [Fact]
    public async Task Late_commit_with_smaller_id_is_delivered()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var early = EventSamples.Create(company, "early");
        var late = EventSamples.Create(company, "late");
        await using var first = await db.OpenAsync(Ct);
        await using var firstTransaction = await first.BeginTransactionAsync(Ct);
        await using var second = await db.OpenAsync(Ct);
        await using var secondTransaction = await second.BeginTransactionAsync(Ct);
        await InsertAsync(first, firstTransaction, early);
        await InsertAsync(second, secondTransaction, late);

        await secondTransaction.CommitAsync(Ct);
        Assert.Equal([late.Uid], Uids(await feed.ReadNewAsync(Ct)));

        await firstTransaction.CommitAsync(Ct);
        var delivered = await feed.ReadNewAsync(Ct);
        Assert.Equal([early.Uid], Uids(delivered));
        Assert.Empty(await feed.ReadNewAsync(Ct));
    }

    [Fact]
    public async Task Buffered_old_event_is_delivered()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var old = EventSamples.Create(company, at: DateTimeOffset.UtcNow.AddDays(-3));

        await new EventStore(db).AppendAsync([EventSamples.Create(company), old], Ct);

        Assert.Contains(old.Uid, Uids(await feed.ReadNewAsync(Ct)));
    }

    [Fact]
    public async Task Insert_open_across_the_first_call_is_delivered_later()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var open = EventSamples.Create(company, "open");
        var committed = EventSamples.Create(company, "committed");
        await using var connection = await db.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await InsertAsync(connection, transaction, open);
        await new EventStore(db).AppendAsync([committed], Ct);
        var feed = new EventFeed(db, company);

        Assert.Empty(await feed.ReadNewAsync(Ct));
        await transaction.CommitAsync(Ct);

        Assert.Equal([open.Uid], Uids(await feed.ReadNewAsync(Ct)));
        Assert.Empty(await feed.ReadNewAsync(Ct));
    }

    [Fact]
    public async Task Window_follows_the_database_clock()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var start = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);
        var clock = new Queue<DateTime>([start, start.AddSeconds(1), start.AddSeconds(120), start.AddSeconds(121)]);
        var feed = new EventFeed(db, company, (_, _) => Task.FromResult(clock.Dequeue()));
        await feed.ReadNewAsync(Ct);
        var late = EventSamples.Create(company, "late");
        var seen = EventSamples.Create(company, "seen");
        await using var connection = await db.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await InsertAsync(connection, transaction, late);
        await new EventStore(db).AppendAsync([seen], Ct);
        Assert.Equal([seen.Uid], Uids(await feed.ReadNewAsync(Ct)));
        Assert.Empty(await feed.ReadNewAsync(Ct));

        await transaction.CommitAsync(Ct);

        Assert.Empty(await feed.ReadNewAsync(Ct));
    }

    [Fact]
    public async Task Clock_of_the_feed_is_the_clock_of_the_database()
    {
        var db = await fixture.OpenAsync(Ct);
        await using var connection = await db.OpenAsync(Ct);
        await connection.ExecuteAsync(new CommandDefinition("SET timestamp = 1000000000", cancellationToken: Ct));

        Assert.Equal(2001, (await EventFeed.DatabaseClock(connection, Ct)).Year);
    }

    [Fact]
    public async Task Other_company_is_invisible()
    {
        var db = await fixture.OpenAsync(Ct);
        var (mine, other) = (Guid.NewGuid(), Guid.NewGuid());
        var myFeed = new EventFeed(db, mine);
        var otherFeed = new EventFeed(db, other);
        await myFeed.ReadNewAsync(Ct);
        await otherFeed.ReadNewAsync(Ct);

        await new EventStore(db).AppendAsync([EventSamples.Create(other, "secret of the other company")], Ct);

        Assert.Empty(await myFeed.ReadNewAsync(Ct));
        Assert.Equal("secret of the other company", Assert.Single(await otherFeed.ReadNewAsync(Ct)).Event.Summary);
    }

    [Fact]
    public async Task Delivered_rows_are_not_read_again()
    {
        var (db, company, feed) = await DeliveredLargeEventsAsync();
        var small = EventSamples.Create(company);
        await new EventStore(db).AppendAsync([small], Ct);
        var before = await SessionStatusAsync(db, "Bytes_sent");

        var delivered = await feed.ReadNewAsync(Ct);

        Assert.Equal([small.Uid], Uids(delivered));
        Assert.InRange(await SessionStatusAsync(db, "Bytes_sent") - before, 0, LargeDetail);
    }

    [Fact]
    public async Task Nothing_new_reads_only_ids()
    {
        var (db, _, feed) = await DeliveredLargeEventsAsync();
        var selects = await SessionStatusAsync(db, "Com_select");
        var bytes = await SessionStatusAsync(db, "Bytes_sent");

        Assert.Empty(await feed.ReadNewAsync(Ct));

        Assert.InRange(await SessionStatusAsync(db, "Bytes_sent") - bytes, 0, LargeDetail);
        Assert.Equal(2, await SessionStatusAsync(db, "Com_select") - selects);
    }

    [Fact]
    public async Task Failed_read_delivers_everything_next_time()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var reads = 0;
        var feed = new EventFeed(db, company, EventFeed.DatabaseClock,
            async connection => { if (++reads == 2) await connection.DisposeAsync(); });
        await feed.ReadNewAsync(Ct);
        var events = Enumerable.Range(0, 600).Select(_ => EventSamples.Create(company)).ToList();
        await new EventStore(db).AppendAsync(events, Ct);

        await Assert.ThrowsAnyAsync<Exception>(() => feed.ReadNewAsync(Ct));

        Assert.Equal(events.Select(e => e.Uid), Uids(await feed.ReadNewAsync(Ct)));
    }

    [Fact]
    public async Task More_than_one_batch_keeps_the_order()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var reads = 0;
        var feed = new EventFeed(db, company, EventFeed.DatabaseClock, _ => { reads++; return Task.CompletedTask; });
        await feed.ReadNewAsync(Ct);
        var events = Enumerable.Range(0, 1200).Select(_ => EventSamples.Create(company)).ToList();
        await new EventStore(db).AppendAsync(events, Ct);

        var delivered = await feed.ReadNewAsync(Ct);

        Assert.Equal(events.Select(e => e.Uid), Uids(delivered));
        Assert.Equal(3, reads);
    }

    private async Task<(Database Db, Guid Company, EventFeed Feed)> DeliveredLargeEventsAsync()
    {
        await fixture.OpenAsync(Ct);
        var db = OneSession();
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var detail = new string('x', LargeDetail);
        await new EventStore(db).AppendAsync(
            [EventSamples.Create(company, detail: detail), EventSamples.Create(company, detail: detail)], Ct);
        Assert.Equal(2, (await feed.ReadNewAsync(Ct)).Count);
        return (db, company, feed);
    }

    // every open reuses one server session, so its counters add up
    private Database OneSession() => new(new MySqlConnector.MySqlConnectionStringBuilder(fixture.ConnectionString)
    {
        MaximumPoolSize = 1,
        ConnectionReset = false,
    }.ConnectionString);

    private static async Task<long> SessionStatusAsync(Database db, string name)
    {
        await using var connection = await db.OpenAsync(Ct);
        var row = await connection.QuerySingleAsync<(string Name, string Value)>(
            new CommandDefinition($"SHOW SESSION STATUS LIKE '{name}'", cancellationToken: Ct));
        return long.Parse(row.Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Task InsertAsync(MySqlConnector.MySqlConnection connection, MySqlConnector.MySqlTransaction transaction, FloorEvent e) =>
        connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO events (uid, company_id, device_id, kind, summary, at)
            VALUES (@Uid, @CompanyId, @DeviceId, @Kind, @Summary, @At)
            """, new { e.Uid, e.CompanyId, e.DeviceId, e.Kind, e.Summary, At = e.At.UtcDateTime }, transaction, cancellationToken: Ct));
}
