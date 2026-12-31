using System.Diagnostics;
using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerStuckTests : RunnerTestBase
{
    private static readonly string Big = new('x', 512 * 1024);

    private readonly ManualTimeProvider _time = new(DateTimeOffset.UtcNow);

    [Fact]
    public void Default_limits_are_60_seconds_to_accept_and_5_seconds_to_answer_an_interrupt()
    {
        Assert.Equal(new StuckLimits(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5)), StuckLimits.Default);
        Assert.Equal(TimeSpan.FromSeconds(30), StuckLimits.Default.QuietWait);
        Assert.Equal(TimeSpan.FromMinutes(10), StuckLimits.Default.TasksWait);
    }

    [Fact]
    public async Task Long_tool_does_not_count_as_stuck()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, QueueHeld, """{"sleepMs":1500}""", AcceptHeld, Result("fertig"))
            .Script(Init("s1"), Accept, Result("neu gestartet"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync("Nachtrag", Token);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageQueued));

        _time.Advance(StuckLimits.Default.AcceptWait);
        await Task.Delay(200, Token);
        _time.Advance(StuckLimits.Default.InterruptWait);

        Assert.Equal("fertig", (await run.WaitAsync(Limit, Token)).Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Events_of_a_task_do_not_delay_a_message_that_never_arrived()
    {
        var harness = Harness(time: _time, limits: StuckLimits.Default);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Result("eins"), Hold, """{"sleepMs":1500}""", ToolUse("Bash", new { }), WaitInterrupt, Hang)
            .Script(Init("s1"), Accept, Result("zwei"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is TurnEnded));
        await harness.Runner.SayAsync("Nachtrag", Token);
        await WaitForInputsAsync(harness, 2);
        _time.Advance(StuckLimits.Default.AcceptWait * 0.7);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is ToolCalled));

        _time.Advance(StuckLimits.Default.AcceptWait * 0.35);

        await WaitForInputsAsync(harness, 3);
        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));
        await run.WaitAsync(Limit, Token);
    }

    [Fact]
    public async Task Queued_message_without_a_turn_is_stuck()
    {
        var harness = Harness(time: _time);
        harness.Script(Hold, QueueHeld, WaitInterrupt, Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageQueued));

        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));

        Assert.Equal("fertig", (await run.WaitAsync(Limit, Token)).Text);
        Assert.Single(FakeClaudeLog.Read(harness.Run.LogPath), IsInterrupt);
    }

    [Fact]
    public async Task Queued_message_between_turns_is_stuck()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, Result("eins"), QueueHeld, WaitInterrupt, Hang).Script(Init("s1"), Accept, Result("zwei"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync("Nachtrag", Token);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageQueued));

        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));

        Assert.Equal("zwei", (await run.WaitAsync(Limit, Token)).Text);
    }

    [Fact]
    public async Task Queued_message_waits_from_the_last_event_after_a_long_turn()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, QueueHeld, """{"sleepMs":1000}""", Result("eins"), """{"sleepMs":1500}""", Init("s1"), AcceptHeld, Result("zwei"))
            .Script(Init("s1"), Accept, Result("neu gestartet"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync("Nachtrag", Token);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageQueued));
        _time.Advance(TimeSpan.FromMinutes(5));
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is TurnEnded));

        _time.Advance(StuckLimits.Default.AcceptWait - TimeSpan.FromSeconds(1));

        Assert.Equal("zwei", (await run.WaitAsync(Limit, Token)).Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Queued_message_clears_the_interrupt_so_the_next_stuck_message_is_interrupted_again()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, AnswerInterrupt, QueueHeld, Hold, WaitInterrupt, Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync("Zweite", Token);
        await WaitForInputsAsync(harness, 2);
        _time.Advance(StuckLimits.Default.AcceptWait);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageQueued));
        await harness.Runner.SayAsync("Dritte", Token);
        await WaitForInputsAsync(harness, 4);

        _time.Advance(StuckLimits.Default.AcceptWait);

        await WaitForInputsAsync(harness, 5);
        Assert.Equal(2, FakeClaudeLog.Read(harness.Run.LogPath).Count(IsInterrupt));
        Assert.Single(harness.Launches);
        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));
        await run.WaitAsync(Limit, Token);
    }

    private static bool IsInterrupt(JsonElement entry) => entry.HasKind("input") && entry.GetProperty("line").GetString()!.Contains("\"interrupt\"");

    [Fact]
    public async Task Message_never_queued_is_stuck()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, WaitInterrupt, Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync("Nachtrag", Token);
        await WaitForInputsAsync(harness, 2);

        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));

        Assert.Equal("fertig", (await run.WaitAsync(Limit, Token)).Text);
    }

    [Fact]
    public async Task Limit_during_a_blocked_write_parks_the_run()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, """{"sleepMs":1500}""", Limit("allowed", Reset, overage: true), Hang);
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync(Big, Token);

        var result = await run.WaitAsync(TimeSpan.FromSeconds(20), Token);
        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Message_said_during_a_blocked_write_follows_it()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, """{"sleepMs":1000}""", Accept, Accept, Result("fertig"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync(Big, Token);
        await Task.Delay(300, Token);

        await harness.Runner.SayAsync("Nachtrag", Token);

        var result = await run.WaitAsync(TimeSpan.FromSeconds(15), Token);
        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal(["Arbeite", Big, "Nachtrag"], (await harness.MessagesPerProcessAsync(1))[0]);
    }

    [Fact]
    public async Task Blocked_first_message_is_stopped_by_the_clock()
    {
        var harness = Harness(time: _time);
        harness.Script(Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync(Big);

        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
    }

    [Fact]
    public async Task Cancel_works_during_a_blocked_write()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Hang);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = harness.RunAsync(ct: cancellation.Token);
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync(Big, Token);
        await Task.Delay(300, Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(20), Token));
    }

    [Fact]
    public async Task Stuck_after_a_blocked_write_is_stopped_by_the_clock()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        await harness.Runner.SayAsync(Big, Token);

        await AdvanceUntilAsync(_time, () => harness.Launches.Count >= 2, TimeSpan.FromSeconds(1));

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
        Assert.Equal(2, harness.Launches.Count);
    }

    [Fact]
    public async Task Stuck_session_is_stopped_once_the_interrupt_wait_has_passed()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), WaitInput, WaitInterrupt, Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);
        _time.Advance(StuckLimits.Default.AcceptWait);
        await WaitForInputsAsync(harness, 2);
        var watch = Stopwatch.StartNew();

        _time.Advance(StuckLimits.Default.InterruptWait);

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(TimeSpan.FromSeconds(4), Token)).Outcome);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task Accepted_message_clears_the_interrupt_so_the_next_stuck_message_is_interrupted_again()
    {
        var harness = Harness(time: _time);
        harness.Script(
            Init("s1"), Hold, AnswerInterrupt, AcceptHeld, Hold, AnswerInterrupt, AcceptHeld, Result("fertig"));
        var run = harness.RunAsync("Erste");
        await WaitForInputsAsync(harness, 1);
        _time.Advance(StuckLimits.Default.AcceptWait);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is MessageAccepted));
        await harness.Runner.SayAsync("Zweite", Token);
        await WaitForInputsAsync(harness, 3);

        _time.Advance(StuckLimits.Default.AcceptWait);

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Crashes_ten_minutes_apart_never_use_up_the_budget()
    {
        var harness = Harness(time: _time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Crash)
            .Script(Init("s1"), Accept, Result("fertig"));
        harness.BeforeStart = _ =>
        {
            _time.Advance(TimeSpan.FromMinutes(11));
            return Task.CompletedTask;
        };

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal(5, harness.Launches.Count);
    }
}
