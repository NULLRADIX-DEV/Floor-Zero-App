namespace FloorZero.Data;

internal sealed class RetrySchedule<TKey>(TimeProvider time)
    where TKey : notnull
{
    private readonly Dictionary<TKey, (TimeSpan Delay, long Since)> _waiting = [];

    public bool IsDue(TKey key) => !_waiting.TryGetValue(key, out var entry) || time.GetElapsedTime(entry.Since) >= entry.Delay;

    public void Delay(TKey key)
    {
        var delay = _waiting.TryGetValue(key, out var entry) ? Backoff.Next(entry.Delay) : Backoff.First;
        _waiting[key] = (delay, time.GetTimestamp());
    }

    public void Prune(IReadOnlyCollection<TKey> present)
    {
        foreach (var gone in _waiting.Keys.Except(present).ToList())
        {
            _waiting.Remove(gone);
        }
    }
}
