namespace FloorZero.Host.App.Contracts;

public sealed record MemoryBranchView(string Branch, string Title);

public sealed record MemoryView(Guid Id, string Branch, string BranchTitle, string Title, string Text, string Source, DateTimeOffset ChangedAt);

// Branches holds every branch, also the empty ones
public sealed record MemoryList(IReadOnlyList<MemoryBranchView> Branches, IReadOnlyList<MemoryView> Entries);

public sealed record SearchMemoryRequest(string Words, string? Branch);

// ChangedAt is the one that was read, null for a new entry
public sealed record SaveMemoryRequest(Guid? Id, string Branch, string Title, string Text, DateTimeOffset? ChangedAt);

public sealed record DeleteMemoryRequest(Guid Id);
