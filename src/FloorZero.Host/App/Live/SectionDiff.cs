using System.Text.Json;

namespace FloorZero.Host.App.Live;

// Remembers only the last read. A flow that repeats itself does so in the very next one
public sealed class SectionDiff
{
    private Dictionary<string, byte[]> _last = [];

    // Size of what the last read changed
    public int ChangedBytes { get; private set; }

    public (IReadOnlyList<ILiveItem> Changed, IReadOnlyList<string> Gone) Take(IReadOnlyList<ILiveItem> items)
    {
        var now = new Dictionary<string, byte[]>(items.Count);
        foreach (var item in items) now[item.Key] = JsonSerializer.SerializeToUtf8Bytes(item, item.GetType(), AppJson.Options);

        var changed = items.Where(item => !_last.TryGetValue(item.Key, out var old) || !old.AsSpan().SequenceEqual(now[item.Key])).ToList();
        var gone = _last.Keys.Where(key => !now.ContainsKey(key)).ToList();
        _last = now;
        ChangedBytes = changed.Sum(item => now[item.Key].Length);
        return (changed, gone);
    }
}
