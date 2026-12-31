namespace FloorZero.Core.Events;

public sealed class DeliveryWindow
{
    private readonly TimeSpan _span;
    private readonly Queue<(DateTime At, long Highest)> _polls = new();
    private readonly HashSet<long> _delivered;
    private long _highest;

    public DeliveryWindow(TimeSpan span, DateTime now, long floor, IEnumerable<long> delivered)
    {
        _span = span;
        _delivered = [.. delivered];
        Floor = floor;
        _highest = _delivered.Count == 0 ? floor : Math.Max(floor, _delivered.Max());
        _polls.Enqueue((now, _highest));
    }

    public DeliveryWindow(TimeSpan span, DateTime now, long highest)
        : this(span, now, highest, [])
    {
    }

    public long Floor { get; private set; }

    internal int Remembered => _delivered.Count;

    public bool IsNew(long id) => id > Floor && !_delivered.Contains(id);

    public bool TryDeliver(long id)
    {
        if (!IsNew(id)) return false;
        _delivered.Add(id);
        _highest = Math.Max(_highest, id);
        return true;
    }

    public void Advance(DateTime now)
    {
        _polls.Enqueue((now, _highest));
        while (now - _polls.Peek().At >= _span) Floor = _polls.Dequeue().Highest;
        _delivered.RemoveWhere(id => id <= Floor);
    }
}
