using FloorZero.Core.Events;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerStopTests : RunnerTestBase
{
    [Fact]
    public async Task Cancel_keeps_what_the_process_already_said()
    {
        var harness = Harness();
        harness.Script(Hold, Init("s1"), AcceptHeldAfter(LimitLine("allowed", Reset, overage: true)), Mark, Hang);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var run = harness.Runner.RunAsync(harness.Run.Launch(), "Los", claudeEvent =>
        {
            if (claudeEvent is SessionStarted)
            {
                cancellation.Cancel();
                WaitForMark(harness);
                cancellation.Token.ThrowIfCancellationRequested();
            }
        }, cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit, Token));
        Assert.True(harness.Account.StatusFor().Full);
        Assert.Empty(harness.Runner.Undelivered);
    }

    [Fact]
    public async Task Failing_listener_gets_the_rest_and_its_first_error_goes_on()
    {
        var harness = Harness();
        harness.Script(Hold, Init("s1"), AcceptHeldAfter(LimitLine("allowed", Reset, overage: true)), Mark, Hang);
        var calls = 0;

        var run = harness.Runner.RunAsync(harness.Run.Launch(), "Los", _ =>
        {
            WaitForMark(harness);
            throw new IOException($"listener failed {++calls}");
        }, Token);

        var error = await Assert.ThrowsAsync<IOException>(() => run.WaitAsync(Limit, Token));
        Assert.Equal("listener failed 1", error.Message);
        Assert.Equal(3, calls);
        Assert.True(harness.Account.StatusFor().Full);
        Assert.Empty(harness.Runner.Undelivered);
    }

    [Fact]
    public async Task Listener_failing_on_the_rest_keeps_the_cancellation()
    {
        var harness = Harness();
        harness.Script(Hold, Init("s1"), AcceptHeldAfter(LimitLine("allowed", Reset, overage: true)), Mark, Hang);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var rest = 0;

        var run = harness.Runner.RunAsync(harness.Run.Launch(), "Los", claudeEvent =>
        {
            if (claudeEvent is SessionStarted)
            {
                cancellation.Cancel();
                WaitForMark(harness);
                cancellation.Token.ThrowIfCancellationRequested();
            }

            rest++;
            throw new IOException("listener failed");
        }, cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit, Token));
        Assert.Equal(2, rest);
    }

    // Blocks the loop on purpose, the listener is synchronous
    private static void WaitForMark(RunnerHarness harness) =>
        Assert.True(SpinWait.SpinUntil(() => FakeClaudeLog.Read(harness.Run.LogPath).Any(entry => entry.HasKind("mark")), Limit));
}
