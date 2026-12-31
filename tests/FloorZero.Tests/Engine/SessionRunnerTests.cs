using System.Diagnostics;
using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class SessionRunnerTests : RunnerTestBase
{
    [Fact]
    public async Task Full_account_parks_and_goes_on_after_its_reset()
    {
        var time = new ManualTimeProvider();
        var reset = time.GetUtcNow().AddHours(2);
        var harness = Harness(time: time);
        var transcript = harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", reset), Hang).Script(Init("s1"), Accept, Result("fertig"));

        var parked = await harness.RunAsync("Baue das Ding").WaitAsync(Limit, Token);
        var early = await harness.RunAsync(Continue).WaitAsync(Limit, Token);
        time.Advance(TimeSpan.FromHours(2));
        var result = await harness.RunAsync(Continue, template: harness.Run.Launch() with { ResumeFrom = parked.TranscriptPath }).WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, reset), (parked.Outcome, parked.RetryAt));
        Assert.Equal((RunOutcome.Parked, reset), (early.Outcome, early.RetryAt));
        Assert.Equal((RunOutcome.Finished, "fertig", "s1"), (result.Outcome, result.Text, result.SessionId));
        Assert.Equal(2, harness.Launches.Count);
        Assert.Equal(transcript, harness.Launches[1].ResumeFrom);
        Assert.All(harness.Launches, launch => Assert.Equal(harness.Account.Account.ConfigDirectory, launch.ConfigDirectory));
        Assert.Equal([["Baue das Ding"], [Continue]], await harness.MessagesPerProcessAsync(2));
    }

    [Fact]
    public async Task Full_account_uses_api_once_with_budget_5_and_parks()
    {
        var harness = Harness(apiKey: "sk-test-key");
        var transcript = harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Result("fast fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(Reset, result.RetryAt);
        Assert.Equal("fast fertig", result.Text);
        Assert.Equal(2, harness.Launches.Count);
        Assert.Equal("sk-test-key", harness.Launches[1].ApiKey);
        Assert.Equal(5m, harness.Launches[1].MaxBudgetUsd);
        Assert.Equal(transcript, harness.Launches[1].ResumeFrom);
        var messages = await harness.MessagesPerProcessAsync(2);
        Assert.Equal(["Das Konto ist voll. Fehlt nur noch wenig, mach es fertig. Sonst committe, pushe deinen Branch, notiere den Stand und hör auf. Beginne nichts Neues."], messages[1]);
        Assert.Null(harness.Launches[0].ApiKey);
    }

    [Fact]
    public async Task Full_before_start_parks_without_process()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.Account.Report(new LimitReported("rejected", Reset, 1));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(Reset, result.RetryAt);
        Assert.Empty(harness.Launches);
    }

    [Fact]
    public async Task No_api_key_parks_with_retry_time()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(Reset, result.RetryAt);
        Assert.Contains("kein API-Schlüssel", result.Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Api_run_that_fails_still_parks()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Result("Budget exceeded", isError: true));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(Reset, result.RetryAt);
        Assert.Equal(2, harness.Launches.Count);
    }

    [Fact]
    public async Task Crash_in_the_api_run_starts_no_second_one()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Crash);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(2, harness.Launches.Count);
    }

    [Fact]
    public async Task Crash_resumes_same_session()
    {
        var harness = Harness();
        var transcript = harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal(transcript, harness.Launches[1].ResumeFrom);
        Assert.Equal(harness.Launches[0].ConfigDirectory, harness.Launches[1].ConfigDirectory);
        Assert.Null(harness.Launches[1].ApiKey);
    }

    [Fact]
    public async Task Third_crash_fails()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Crash);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Contains("abgestürzt", result.Text);
        Assert.Equal(3, harness.Launches.Count);
    }

    [Fact]
    public async Task Crash_before_any_work_restarts_with_the_same_message()
    {
        var harness = Harness();
        harness.Script(Crash).Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync("Starte neu").WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Null(harness.Launches[1].ResumeFrom);
        Assert.Equal(["Starte neu"], (await harness.MessagesPerProcessAsync(2))[1]);
    }

    [Fact]
    public async Task Message_while_running_reaches_session()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Accept, Result("fertig"));
        var run = harness.RunAsync("Erste");
        await FakeClaudeLog.WaitForAsync(harness.Run.LogPath, log => log.Any(entry => entry.HasKind("input")), Token);

        await harness.Runner.SayAsync("Zweite", Token);

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
        Assert.Equal(["Erste", "Zweite"], (await harness.MessagesPerProcessAsync(1))[0]);
    }

    [Fact]
    public async Task Stuck_session_is_interrupted_then_resumed_with_message()
    {
        var harness = Harness(limits: new StuckLimits(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)));
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, """{"waitInput":true}""", """{"answerInterrupt":true}""", Hang).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync("Erste");
        await FakeClaudeLog.WaitForAsync(harness.Run.LogPath, log => log.Any(entry => entry.HasKind("input")), Token);

        await harness.Runner.SayAsync("Ändere das", Token);

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
        var messages = await harness.MessagesPerProcessAsync(2);
        Assert.Equal(["Erste", "Ändere das"], messages[0]);
        var second = Assert.Single(messages[1]);
        Assert.Equal($"{Continue}\n\nÄndere das", second);
        Assert.Contains(FakeClaudeLog.Read(harness.Run.LogPath), entry => entry.HasKind("input") && entry.GetProperty("line").GetString()!.Contains("\"interrupt\""));
    }

    [Fact]
    public async Task Unaccepted_message_moves_to_the_next_start()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, """{"waitInput":true}""", Crash).Script(Init("s1"), Accept, Result("fertig"));
        var run = harness.RunAsync("Erste");
        await FakeClaudeLog.WaitForAsync(harness.Run.LogPath, log => log.Any(entry => entry.HasKind("input")), Token);

        await harness.Runner.SayAsync("Noch etwas", Token);

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
        Assert.Equal([$"{Continue}\n\nNoch etwas"], (await harness.MessagesPerProcessAsync(2))[1]);
    }

    [Fact]
    public async Task Message_during_a_restart_arrives_once()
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
        var run = harness.RunAsync("Erste");
        await restarting.Task.WaitAsync(Limit, Token);

        await harness.Runner.SayAsync("Zwischendurch", Token);
        gate.SetResult();

        Assert.Equal(RunOutcome.Finished, (await run.WaitAsync(Limit, Token)).Outcome);
        var messages = await harness.MessagesPerProcessAsync(2);
        Assert.Equal([Continue, "Zwischendurch"], messages[1]);
        Assert.Single(messages.SelectMany(process => process), text => text.Contains("Zwischendurch"));
    }

    [Fact]
    public async Task Missing_transcript_fails_with_clear_text()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Contains("Protokoll der Sitzung s1", result.Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Overage_during_a_run_parks_it()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("allowed", Reset, overage: true), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, Reset), (result.Outcome, result.RetryAt));
        Assert.True(harness.Account.StatusFor().Full);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Unusable_account_fails_with_reason()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Unusable("account_on_hold"), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal("Das Konto ist nicht nutzbar: gesperrt.", result.Text);
        Assert.Equal("account_on_hold", harness.Account.StatusFor().Unusable);
        Assert.Contains(harness.Events, claudeEvent => claudeEvent is AccountUnusable { Error: "account_on_hold" });
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Failed_turn_with_subtype_success_fails_the_run()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("Not logged in", isError: true));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal("Not logged in", result.Text);
    }

    [Fact]
    public async Task Next_process_keeps_the_launch()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Result("fertig"));
        var template = harness.Run.Launch() with { RolePromptFile = "role.md", McpConfigFile = "mcp.json", Model = "sonnet" };

        await harness.RunAsync(template: template).WaitAsync(Limit, Token);

        var first = harness.Launches[0];
        Assert.Equal(first with { ResumeFrom = null }, harness.Launches[1] with { ResumeFrom = null });
        Assert.Equal(first with { ResumeFrom = null }, harness.Launches[2] with { ResumeFrom = null, ApiKey = null, MaxBudgetUsd = null });
    }

    [Fact]
    public async Task Lease_is_returned_when_start_throws()
    {
        var harness = Harness();
        harness.BeforeStart = _ => throw new IOException("start failed");

        await Assert.ThrowsAsync<IOException>(() => harness.RunAsync());

        Assert.Equal(0, harness.Account.StatusFor().Running);
    }

    [Fact]
    public async Task Cancel_starts_no_further_process()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hang);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = harness.RunAsync(ct: cancellation.Token);
        var log = await FakeClaudeLog.WaitForAsync(harness.Run.LogPath, entries => entries.Any(entry => entry.HasKind("input")), Token);
        var pid = log.First(entry => entry.HasKind("start")).GetProperty("pid").GetInt32();

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit, Token));
        Assert.Single(harness.Launches);
        Assert.Equal(0, harness.Account.StatusFor().Running);
        Assert.True(await HasExitedAsync(pid));
    }

    [Fact]
    public async Task Key_appears_in_no_text()
    {
        const string key = "sk-ant-secret-0000";
        var harness = Harness(apiKey: key);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(key, harness.Launches[1].ApiKey);
        var texts = new[] { result.Text, result.SessionId, result.TranscriptPath, result.ToString(), harness.Launches[1].ToString(), string.Join('\n', harness.Events) };
        Assert.All(texts, text => Assert.DoesNotContain(key, text ?? ""));
        Assert.DoesNotContain(key, File.ReadAllText(harness.Run.LogPath));
    }

    [Fact]
    public async Task Say_without_a_run_or_after_it_throws()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Runner.SayAsync("zu früh", Token));

        await harness.RunAsync().WaitAsync(Limit, Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Runner.SayAsync("zu spät", Token));
    }

    [Fact]
    public async Task Second_run_at_the_same_time_is_refused()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Hang);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = harness.RunAsync(ct: cancellation.Token);
        await FakeClaudeLog.WaitForAsync(harness.Run.LogPath, log => log.Any(entry => entry.HasKind("start")), Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.RunAsync());

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit, Token));
    }

    private static async Task<bool> HasExitedAsync(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
            timeout.CancelAfter(Limit);
            await process.WaitForExitAsync(timeout.Token);
            return true;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }
}
