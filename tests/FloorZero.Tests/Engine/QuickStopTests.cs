using System.Diagnostics;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

[Collection("Timing")]
public sealed class QuickStopTests : IAsyncDisposable
{
    private const string Child = """{"spawnHolder":true}""";

    private readonly FakeClaudeRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task Session_with_three_children_ends_within_two_seconds_on_a_busy_machine()
    {
        var ct = TestContext.Current.CancellationToken;
        using var load = new BusyMachine();
        for (var round = 0; round < 3; round++)
        {
            File.Delete(_run.LogPath);
            var session = await _run.StartAsync(Child, Child, Child, Mark, Hang);
            var log = await FakeClaudeLog.WaitForAsync(_run.LogPath, entries => entries.Any(entry => entry.HasKind("mark")), ct);
            var children = log.Where(entry => entry.HasKind("child")).Select(entry => Process.GetProcessById(entry.GetProperty("pid").GetInt32())).ToList();
            children.ForEach(child => _ = child.SafeHandle);

            var clock = Stopwatch.StartNew();
            await session.StopAsync(TimeSpan.Zero);
            Assert.All(children, child => Assert.True(child.WaitForExit(TimeSpan.FromMinutes(1))));

            Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        }
    }
}
