using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerBackgroundTests : RunnerTestBase
{
    private const string Pause = """{"sleepMs":1500}""";

    private readonly ManualTimeProvider _time = new(DateTimeOffset.UtcNow);

    [Fact]
    public async Task Run_waits_for_background_tasks()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Tasks(1), Result("gestartet"), Pause, Tasks(0), Init("s1"), Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal("fertig", result.Text);
    }

    [Fact]
    public async Task Run_waits_for_the_turn_after_the_last_task()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Result("eins"), Tasks(0), Init("s1"), Pause, Result("zwei"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Count(claudeEvent => claudeEvent is SessionStarted) == 2);

        _time.Advance(StuckLimits.Default.QuietWait * 2);

        Assert.Equal("zwei", (await run.WaitAsync(Limit, Token)).Text);
    }

    [Fact]
    public async Task Silent_tool_after_an_empty_task_list_does_not_end_the_run()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Result("eins"), Init("s1"), Tasks(0), ToolUse("Bash", new { }), Pause, Result("zwei"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is ToolCalled));

        _time.Advance(StuckLimits.Default.QuietWait * 2);

        Assert.Equal("zwei", (await run.WaitAsync(Limit, Token)).Text);
    }

    [Fact]
    public async Task Silent_turn_longer_than_the_task_limit_goes_on()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Result("eins"), Init("s1"), ToolUse("Bash", new { }), Pause, Tasks(0), Result("zwei"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is ToolCalled));

        _time.Advance(StuckLimits.Default.TasksWait * 2);

        Assert.Equal("zwei", (await run.WaitAsync(Limit, Token)).Text);
    }

    [Fact]
    public async Task Task_that_ends_without_a_turn_does_not_hold_the_run()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Result("eins"), Tasks(0), Hang);
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is BackgroundTasksChanged { Running: 0 }));

        _time.Advance(StuckLimits.Default.QuietWait - TimeSpan.FromSeconds(1));
        await Task.Delay(300, Token);
        Assert.False(run.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(1));

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal("eins", result.Text);
    }

    [Fact]
    public async Task Endless_background_task_ends_the_run_after_the_limit()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Result("Server läuft"), Hang);
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is TurnEnded));

        _time.Advance(StuckLimits.Default.TasksWait - TimeSpan.FromSeconds(1));
        await Task.Delay(300, Token);
        Assert.False(run.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(1));

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.StartsWith("Server läuft", result.Text);
        Assert.Contains("Programme wurden beendet", result.Text);
    }

    [Fact]
    public async Task Events_of_a_running_task_extend_the_limit()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Result("eins"), Pause, ToolUse("Bash", new { }), Pause, Tasks(0), Init("s1"), Result("zwei"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is TurnEnded));
        _time.Advance(StuckLimits.Default.TasksWait * 0.6);
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is ToolCalled));

        _time.Advance(StuckLimits.Default.TasksWait * 0.6);

        Assert.Equal("zwei", (await run.WaitAsync(Limit, Token)).Text);
    }

    [Fact]
    public async Task Failed_turn_with_programs_still_running_is_a_failed_run()
    {
        var harness = Harness(time: _time);
        harness.Script(Init("s1"), Accept, Tasks(1), Aborted(), Hang);
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is TurnEnded));

        _time.Advance(StuckLimits.Default.TasksWait);

        Assert.Equal(RunOutcome.Failed, (await run.WaitAsync(Limit, Token)).Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Exit_before_the_result_of_a_task_is_read_resumes(int code)
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Result("ich warte"), Tasks(0), $$"""{"exit":{{code}}}""").Script(Init("s1"), Accept, Result("behoben"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal("behoben", result.Text);
        Assert.Equal(2, harness.Launches.Count);
    }

    [Fact]
    public async Task Another_exit_code_after_a_failed_turn_still_resumes_for_the_result()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Aborted(), Tasks(0), """{"exit":3}""").Script(Init("s1"), Accept, Result("behoben"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal("behoben", result.Text);
    }

    [Fact]
    public async Task Exits_before_the_result_is_read_use_up_the_crash_budget()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        for (var index = 0; index < 3; index++)
        {
            harness.Script(Init("s1"), Accept, Tasks(1), Result("ich warte"), Tasks(0), Crash);
        }

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal(3, harness.Launches.Count);
    }

    [Fact]
    public async Task Task_list_that_empties_while_the_process_is_stopped_is_still_to_be_read()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Result("ich warte"), Raw(LimitLine("rejected", Reset), TasksLine(0)), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, "Das Konto ist voll."), (result.Outcome, result.Text));
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Exit_code_1_after_an_abort_is_no_crash()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Aborted(), Tasks(0), Crash).Script(Init("s1"), Accept, Result("neu gestartet"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal("", result.Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Failing_process_that_leaves_a_task_uses_up_the_crash_budget()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        for (var index = 0; index < 3; index++)
        {
            harness.Script(Init("s1"), Accept, Tasks(1), Aborted(), Crash);
        }

        harness.Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal(3, harness.Launches.Count);
    }

    [Fact]
    public async Task Exit_code_1_with_a_message_left_counts_as_a_crash()
    {
        var harness = Harness();
        for (var index = 0; index < 3; index++)
        {
            harness.Script(Init("s1"), WaitInput, Aborted(), Crash);
        }

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal(3, harness.Launches.Count);
    }
}
