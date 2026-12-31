using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Host.App.Live;

namespace FloorZero.Tests.Support;

// Keeps what a browser keeps: epoch, number and the items of every section
public sealed class LiveWindow(Func<Guid?, long, LiveReader> follow) : IAsyncDisposable
{
    private IAsyncEnumerator<LiveBatch>? _batches;
    private CancellationTokenSource _leaving = new();
    private Task<bool> _next = Task.FromResult(true);
    private bool _joined;

    public Guid? Epoch { get; private set; }

    public long Seq { get; private set; }

    public int FreshStarts { get; private set; }

    public SortedDictionary<string, object> Items { get; } = new(StringComparer.Ordinal);

    public List<object> Flowed { get; } = [];

    public void Join()
    {
        _leaving = new CancellationTokenSource();
        (_batches, _joined) = (follow(Epoch, Seq).GetAsyncEnumerator(_leaving.Token), true);
    }

    public async Task<LiveBatch> NextAsync()
    {
        if (_batches is null) Join();
        _next = _batches!.MoveNextAsync().AsTask();
        Assert.True(await _next.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Keep(_batches.Current);
        return _batches.Current;
    }

    public async Task<LiveChange> NextChangeAsync()
    {
        var batch = await NextAsync();
        Assert.False(batch.Fresh);
        return Assert.Single(batch.Changes);
    }

    public async Task LeaveAsync()
    {
        if (_batches is null) return;
        await _leaving.CancelAsync();
        await ((Task)_next).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _batches.DisposeAsync();
        _leaving.Dispose();
        _batches = null;
    }

    public async ValueTask DisposeAsync() => await LeaveAsync();

    private void Keep(LiveBatch batch)
    {
        if (batch.Fresh)
        {
            Items.Clear();
            FreshStarts++;
        }
        else
        {
            var onlySaysHello = _joined && batch.Changes.Count == 0;
            Assert.Equal((Epoch, onlySaysHello ? Seq : Seq + 1), (batch.Epoch, batch.Seq));
        }

        (Epoch, Seq, _joined) = (batch.Epoch, batch.Seq, false);
        foreach (var change in batch.Changes)
        {
            if (change.Name == AppContract.Log.Name)
            {
                Flowed.AddRange(change.Items);
                continue;
            }

            foreach (var item in change.Items) Items[$"{change.Name}/{((ILiveItem)item).Key}"] = item;
            var removed = change.Removed?.Select(key => $"{change.Name}/{key}") ?? Items.Keys.Where(key => key.StartsWith($"{change.Name}/"));
            foreach (var key in removed.ToList()) Items.Remove(key);
        }
    }
}
