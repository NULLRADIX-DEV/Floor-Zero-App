using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerMessageTests : RunnerTestBase
{
    [Fact]
    public async Task Say_after_the_last_turn_ended_is_refused()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"), """{"sleepMs":2000}""");
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is TurnEnded));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Runner.SayAsync("Zu spät", Token));

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Empty(result.Undelivered);
    }

    [Fact]
    public async Task Messages_given_at_the_start_reach_claude_together_and_in_order()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.Runner.RunAsync(harness.Run.Launch(), ["eins", "zwei"], _ => { }, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal("eins\n\nzwei", Assert.Single(Assert.Single(await harness.MessagesPerProcessAsync(1))));
    }

    [Fact]
    public async Task Start_messages_no_process_took_are_listed_one_by_one()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Result("fertig"), Crash).Script(Crash).Script(Crash).Script(Crash);

        await harness.Runner.RunAsync(harness.Run.Launch(), ["eins", "zwei"], _ => { }, Token);

        Assert.Equal(["eins", "zwei"], harness.Runner.Undelivered);
    }

    [Fact]
    public async Task Each_message_reports_its_receipt_once()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Hold, Mark, AcceptHeld, AcceptHeld, Result("fertig"));
        var (first, said) = (0, 0);
        var run = harness.Runner.RunAsync(harness.Run.Launch(), [new OutgoingMessage("eins", () => first++)], _ => { }, Token);
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync(new OutgoingMessage("zwei", () => said++), Token);

        await run.WaitAsync(Limit, Token);
        Assert.Equal((1, 1), (first, said));
    }

    [Fact]
    public async Task Message_nobody_read_reports_no_receipt()
    {
        var harness = Harness();
        harness.Script(Crash).Script(Crash).Script(Crash).Script(Crash);
        var received = false;

        await harness.Runner.RunAsync(harness.Run.Launch(), [new OutgoingMessage("eins", () => received = true)], _ => { }, Token);

        Assert.False(received);
    }

    [Fact]
    public async Task Receipt_is_kept_over_a_restart()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, Crash).Script(Init("s1"), Accept, Result("fertig"));
        var received = 0;
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync(new OutgoingMessage("Nachtrag", () => received++), Token);

        await run.WaitAsync(Limit, Token);
        Assert.Equal(1, received);
    }

    [Fact]
    public async Task Say_without_a_run_is_refused()
    {
        var harness = Harness();

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Runner.SayAsync("Niemand da", Token));
    }

    [Fact]
    public async Task Turn_end_with_a_waiting_message_does_not_finish_the_run()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Hold, Result("eins"), AcceptHeld, Result("zwei"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync("Nachtrag", Token);

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal("zwei", result.Text);
    }

    [Fact]
    public async Task Message_said_between_two_processes_is_sent_by_the_next()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Accept, Result("fertig"));
        var restarting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.BeforeStart = async index =>
        {
            if (index == 1)
            {
                restarting.SetResult();
                await gate.Task;
            }
        };
        var run = harness.RunAsync();
        await restarting.Task.WaitAsync(Limit, Token);

        await harness.Runner.SayAsync("Dazwischen", Token);
        gate.SetResult();

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Empty(result.Undelivered);
    }
}
