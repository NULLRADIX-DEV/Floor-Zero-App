using FloorZero.Core.Events;

namespace FloorZero.Data;

internal sealed class EventBuffer(int limit)
{
    private readonly LinkedList<FloorEvent> _items = new();
    private readonly Lock _gate = new();

    public int Add(FloorEvent floorEvent)
    {
        lock (_gate)
        {
            _items.AddLast(floorEvent);
            return DropOldest();
        }
    }

    public IReadOnlyList<FloorEvent> Take()
    {
        lock (_gate)
        {
            var all = _items.ToList();
            _items.Clear();
            return all;
        }
    }

    public int Restore(IReadOnlyList<FloorEvent> events)
    {
        lock (_gate)
        {
            for (var i = events.Count - 1; i >= 0; i--)
            {
                _items.AddFirst(events[i]);
            }

            return DropOldest();
        }
    }

    private int DropOldest()
    {
        var dropped = 0;
        while (_items.Count > limit)
        {
            _items.RemoveFirst();
            dropped++;
        }

        return dropped;
    }
}
