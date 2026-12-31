using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventStoreTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Same_uid_is_stored_once()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var floorEvent = EventSamples.Create(company);

        await new EventStore(db).AppendAsync([floorEvent, floorEvent], Ct);
        await new EventStore(db).AppendAsync([floorEvent], Ct);

        Assert.Single(await feed.ReadNewAsync(Ct));
    }

    [Fact]
    public async Task Event_comes_back_unchanged()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var floorEvent = EventSamples.Create(company, "Größe", string.Concat(Enumerable.Repeat("😀", 16384))) with
        {
            PersonId = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            At = EventSamples.Moment.ToOffset(TimeSpan.FromHours(2)),
        };

        await new EventStore(db).AppendAsync([floorEvent], Ct);

        var stored = Assert.Single(await feed.ReadNewAsync(Ct));
        Assert.Equal(floorEvent, stored.Event);
        Assert.Equal(TimeSpan.Zero, stored.Event.At.Offset);
    }

    [Fact]
    public async Task Many_events_are_stored_in_several_statements()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        var events = Enumerable.Range(0, 250).Select(_ => EventSamples.Create(company)).ToList();

        await new EventStore(db).AppendAsync(events, Ct);

        Assert.Equal(events.Select(e => e.Uid), (await feed.ReadNewAsync(Ct)).Select(stored => stored.Event.Uid));
    }

    [Fact]
    public async Task Data_error_is_rejected_for_good()
    {
        var db = await fixture.OpenAsync(Ct);
        var tooLong = EventSamples.Create() with { Kind = new string('k', 65) };

        await Assert.ThrowsAsync<EventRejectedException>(() => new EventStore(db).AppendAsync([EventSamples.Create(), tooLong], Ct));
    }

    [Fact]
    public async Task Outbox_delivers_to_the_database()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        var feed = new EventFeed(db, company);
        await feed.ReadNewAsync(Ct);
        using var temp = new TempFolder();
        await using var outbox = new EventOutbox(new EventStore(db), Path.Combine(temp.Path, "outbox"), TimeProvider.System);

        outbox.Post(EventSamples.Create(company));
        await outbox.FlushAsync(Ct);

        Assert.Single(await feed.ReadNewAsync(Ct));
    }
}
