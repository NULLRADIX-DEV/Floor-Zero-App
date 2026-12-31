using FloorZero.Host.App;

namespace FloorZero.Tests.Support;

public sealed class ScriptedSource(string name, bool keeps = true, bool needsDatabase = true) : ILiveSource
{
    private volatile Func<CancellationToken, Task<IReadOnlyList<ILiveItem>>> _read = _ => Task.FromResult<IReadOnlyList<ILiveItem>>([]);
    private volatile int _reads;

    public string Name => name;

    public bool Keeps => keeps;

    public bool NeedsDatabase => needsDatabase;

    public int Reads => _reads;

    public ScriptedSource Shows(params ILiveItem[] items)
    {
        _read = _ => Task.FromResult<IReadOnlyList<ILiveItem>>(items);
        return this;
    }

    public ScriptedSource Fails(Exception exception)
    {
        _read = _ => Task.FromException<IReadOnlyList<ILiveItem>>(exception);
        return this;
    }

    public ScriptedSource Waits(Task until)
    {
        _read = async ct =>
        {
            await until.WaitAsync(ct);
            return [];
        };
        return this;
    }

    // Does not even listen to the cancelling
    public ScriptedSource Hangs()
    {
        _read = _ => new TaskCompletionSource<IReadOnlyList<ILiveItem>>().Task;
        return this;
    }

    public ScriptedSource Answers(TimeProvider time, TimeSpan after, params ILiveItem[] items)
    {
        _read = async ct =>
        {
            await Task.Delay(after, time, ct);
            return items;
        };
        return this;
    }

    // Never gets to its first await
    public ScriptedSource Blocks(ManualResetEventSlim until)
    {
        _read = _ =>
        {
            until.Wait();
            return Task.FromResult<IReadOnlyList<ILiveItem>>([]);
        };
        return this;
    }

    // As a driver that first asks the silent server to stop the query
    public ScriptedSource Ignores(Task until, params ILiveItem[] items)
    {
        _read = async ct =>
        {
            await using var stopping = ct.Register(until.Wait);
            await until;
            return items;
        };
        return this;
    }

    public Task<IReadOnlyList<ILiveItem>> ReadAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _reads);
        return _read(ct);
    }
}
