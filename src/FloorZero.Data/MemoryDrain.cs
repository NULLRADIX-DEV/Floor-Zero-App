using FloorZero.Core.Events;

namespace FloorZero.Data;

internal sealed class MemoryDrain(EventBuffer memory, EventSender sender, LossReport losses, TimeProvider time)
{
    private readonly RetrySchedule<Guid> _retries = new(time);

    public async Task RunAsync(CancellationToken ct)
    {
        var held = memory.Take();
        var due = new List<FloorEvent>();
        var waiting = new List<FloorEvent>();
        foreach (var floorEvent in held)
        {
            (_retries.IsDue(floorEvent.Uid) ? due : waiting).Add(floorEvent);
        }

        IReadOnlyList<FloorEvent> kept;
        try
        {
            kept = await sender.SendAsync(due, ct);
        }
        catch
        {
            losses.Count(memory.Restore(held));
            throw;
        }

        foreach (var floorEvent in kept)
        {
            _retries.Delay(floorEvent.Uid);
        }

        IReadOnlyList<FloorEvent> remaining = [.. waiting, .. kept];
        _retries.Prune(remaining.Select(e => e.Uid).ToHashSet());
        losses.Count(memory.Restore(remaining));
    }
}
