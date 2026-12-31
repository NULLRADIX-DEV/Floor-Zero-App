namespace FloorZero.Core.Firm;

public sealed record ProjectPlace(string Name, string Remote, string Path);

// One path per device
public sealed record Project(Guid Id, string Name, string Remote, IReadOnlyDictionary<Guid, string> Paths);
