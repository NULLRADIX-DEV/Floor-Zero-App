namespace FloorZero.Core.Guarding;

public sealed record PowerShellUse(IReadOnlyList<StandingKind> Kinds, IReadOnlyList<string> EachTime, IReadOnlyList<CalledFile> Files, IReadOnlyList<UnseenFile> Unseen,
    IReadOnlyList<string> Running, bool StartsCode, IReadOnlyCollection<string> UnreadWords);
