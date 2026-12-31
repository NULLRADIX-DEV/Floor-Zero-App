using FloorZero.Engine;

namespace FloorZero.Tests.Support;

public static class RepoChecks
{
    public static readonly Func<string, CancellationToken, Task<RepoVerdict>> Allow = (_, _) => Task.FromResult(new RepoVerdict(true, "frei"));
}
