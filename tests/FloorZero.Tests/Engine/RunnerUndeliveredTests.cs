using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerUndeliveredTests : RunnerTestBase
{
    [Fact]
    public async Task Message_said_before_a_park_comes_back()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, WaitInput, Limit("rejected", Reset), Hang);
        var run = harness.RunAsync("Erste");
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync("WICHTIG", Token);

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(["WICHTIG"], result.Undelivered);
    }

    [Fact]
    public async Task Failed_run_returns_the_message_no_process_took()
    {
        var harness = Harness();
        harness.Script(Crash).Script(Crash).Script(Crash);

        var result = await harness.RunAsync("Arbeite").WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal(["Arbeite"], result.Undelivered);
    }

    [Fact]
    public async Task Queued_message_is_undelivered_after_a_crash()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, QueueHeld, Crash).Script(Crash).Script(Crash);
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync("Nachtrag", Token);

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal(["Nachtrag"], result.Undelivered);
    }

    [Fact]
    public async Task Finished_run_has_nothing_undelivered()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Empty(result.Undelivered);
    }

    [Fact]
    public async Task Every_message_said_until_the_end_is_returned_or_refused()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, """{"sleepMs":300}""", Limit("rejected", Reset), Hang);
        var run = harness.RunAsync("Erste");
        var said = new List<string>();

        for (var index = 0; ; index++)
        {
            try
            {
                await harness.Runner.SayAsync($"Nachricht {index}", Token);
                said.Add($"Nachricht {index}");
            }
            catch (InvalidOperationException)
            {
                break;
            }

            await Task.Delay(5, Token);
        }

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(said, result.Undelivered);
    }

    [Fact]
    public async Task Cancelled_run_exposes_the_message_no_process_took()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Hang);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = harness.RunAsync(ct: cancellation.Token);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageAccepted));
        await harness.Runner.SayAsync("Liegt noch", Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit, Token));
        Assert.Equal(["Liegt noch"], harness.Runner.Undelivered);
    }

    [Fact]
    public async Task Next_run_starts_with_nothing_undelivered()
    {
        var harness = Harness();
        harness.Script(Crash).Script(Crash).Script(Crash).Script(Init("s1"), Accept, Result("fertig"));
        await harness.RunAsync().WaitAsync(Limit, Token);
        IReadOnlyList<string>? during = null;
        harness.BeforeStart = _ =>
        {
            during = harness.Runner.Undelivered;
            return Task.CompletedTask;
        };

        await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Empty(during!);
    }
}
