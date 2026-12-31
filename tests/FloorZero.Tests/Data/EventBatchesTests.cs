using FloorZero.Core.Events;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventBatchesTests
{
    private static FloorEvent[] Events(int count, string? detail = null) =>
        Enumerable.Range(0, count).Select(_ => EventSamples.Create(detail: detail)).ToArray();

    [Fact]
    public void No_events_make_no_batch()
    {
        Assert.Empty(EventBatches.Split([]));
    }

    [Fact]
    public void Batches_hold_at_most_100_events_and_keep_every_event()
    {
        var events = Events(250);

        var batches = EventBatches.Split(events).ToList();

        Assert.Equal([100, 100, 50], batches.Select(batch => batch.Count));
        Assert.Equal(events, batches.SelectMany(batch => batch));
    }

    [Fact]
    public void Batches_stay_below_4_MB()
    {
        var batches = EventBatches.Split(Events(30, new string('x', 200_000))).ToList();

        Assert.True(batches.Count > 1);
        Assert.All(batches, batch => Assert.True(batch.Sum(e => e.Detail!.Length) < EventBatches.MaxBytes));
    }

    [Fact]
    public void Batches_count_the_summary()
    {
        var events = Enumerable.Range(0, 30).Select(_ => EventSamples.Create(summary: new string('x', 200_000))).ToArray();

        var batches = EventBatches.Split(events).ToList();

        Assert.True(batches.Count > 1);
        Assert.All(batches, batch => Assert.True(batch.Sum(e => e.Summary.Length) < EventBatches.MaxBytes));
    }

    [Fact]
    public void One_huge_event_gets_its_own_batch()
    {
        var batches = EventBatches.Split([.. Events(1), .. Events(1, new string('x', 5_000_000)), .. Events(1)]).ToList();

        Assert.Equal([1, 1, 1], batches.Select(batch => batch.Count));
    }
}
