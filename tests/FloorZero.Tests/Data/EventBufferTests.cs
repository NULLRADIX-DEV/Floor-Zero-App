using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventBufferTests
{
    [Fact]
    public void Add_drops_the_oldest_and_counts_it()
    {
        var buffer = new EventBuffer(2);
        var events = Enumerable.Range(0, 3).Select(_ => EventSamples.Create()).ToList();

        Assert.Equal(0, buffer.Add(events[0]));
        Assert.Equal(0, buffer.Add(events[1]));
        Assert.Equal(1, buffer.Add(events[2]));

        Assert.Equal(events.Skip(1), buffer.Take());
    }

    [Fact]
    public void Restore_puts_events_back_in_front_and_keeps_the_newest_within_the_limit()
    {
        var buffer = new EventBuffer(3);
        var taken = Enumerable.Range(0, 3).Select(_ => EventSamples.Create()).ToList();
        var newer = Enumerable.Range(0, 2).Select(_ => EventSamples.Create()).ToList();
        newer.ForEach(e => buffer.Add(e));

        var dropped = buffer.Restore(taken);

        Assert.Equal(2, dropped);
        Assert.Equal(new[] { taken[2], newer[0], newer[1] }, buffer.Take());
    }

    [Fact]
    public void Take_empties_the_buffer()
    {
        var buffer = new EventBuffer(3);
        buffer.Add(EventSamples.Create());

        Assert.Single(buffer.Take());
        Assert.Empty(buffer.Take());
    }
}
