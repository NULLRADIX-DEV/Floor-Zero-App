namespace FloorZero.Host.App.Contracts;

// Removed is null when the host can no longer read the section, then nothing is known about it
public sealed record LiveChange(string Name, IReadOnlyList<object> Items, IReadOnlyList<string>? Removed);

public sealed record LiveBatch(Guid Epoch, long Seq, bool Fresh, IReadOnlyList<LiveChange> Changes);
