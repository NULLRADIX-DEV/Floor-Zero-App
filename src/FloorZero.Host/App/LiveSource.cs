namespace FloorZero.Host.App;

public interface ILiveItem
{
    string Key { get; }
}

// Whole state, part of every fresh start
public sealed record SectionShape<T>(string Name) where T : ILiveItem;

// Only what is new or changed
public sealed record FlowShape<T>(string Name) where T : ILiveItem;

public interface ILiveSource
{
    string Name { get; }

    // True for a section, false for a flow
    bool Keeps { get; }

    // Sources without it are read first and also before the host is ready
    bool NeedsDatabase { get; }

    Task<IReadOnlyList<ILiveItem>> ReadAsync(CancellationToken ct);
}

public abstract class LiveSection<T>(SectionShape<T> shape) : ILiveSource
    where T : class, ILiveItem
{
    public string Name => shape.Name;

    public bool Keeps => true;

    public virtual bool NeedsDatabase => true;

    public abstract Task<IReadOnlyList<T>> ReadAsync(CancellationToken ct);

    async Task<IReadOnlyList<ILiveItem>> ILiveSource.ReadAsync(CancellationToken ct) => await ReadAsync(ct);
}

public abstract class LiveFlow<T>(FlowShape<T> shape) : ILiveSource
    where T : class, ILiveItem
{
    public string Name => shape.Name;

    public bool Keeps => false;

    public virtual bool NeedsDatabase => true;

    public abstract Task<IReadOnlyList<T>> ReadNewAsync(CancellationToken ct);

    async Task<IReadOnlyList<ILiveItem>> ILiveSource.ReadAsync(CancellationToken ct) => await ReadNewAsync(ct);
}
