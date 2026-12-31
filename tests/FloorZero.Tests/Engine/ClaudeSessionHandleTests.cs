using System.Diagnostics;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

[Collection(typeof(EnvironmentCollection))]
public sealed class ClaudeSessionHandleTests : IAsyncDisposable
{
    private const int Rounds = 80;
    private const int Allowed = 80;

    private readonly FakeClaudeRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task Sessions_nobody_disposes_do_not_leak_handles()
    {
        _run.WriteScript("""{"exit":0}""");
        await RunSessionsAsync(5);

        var before = SettledHandleCount();
        await RunSessionsAsync(Rounds);
        var grew = SettledHandleCount() - before;

        Assert.True(grew <= Allowed, $"Handles grew by {grew} over {Rounds} sessions");
    }

    private static int SettledHandleCount()
    {
        for (var pass = 0; pass < 3; pass++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return HandleCount();
    }

    private static int HandleCount() =>
        OperatingSystem.IsWindows() ? Process.GetCurrentProcess().HandleCount : Directory.GetFileSystemEntries("/proc/self/fd").Length;

    private async Task RunSessionsAsync(int count)
    {
        for (var index = 0; index < count; index++)
        {
            var session = await _run.StartAsync();
            await session.Exited.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }
}
