using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerApiRunTests : RunnerTestBase
{
    private const string Key = "sk-ant-secret-0000";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Account_closing_before_the_result_of_a_task_is_read_parks_without_paying(bool failed)
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Result("ich warte", failed), Tasks(0), Hang).Script(Init("s1"), Accept, Result("bezahlt"));
        var run = harness.RunAsync();
        await Wait.UntilAsync(() => harness.Events.Any(claudeEvent => claudeEvent is BackgroundTasksChanged { Running: 0 }));

        harness.Account.Report(new LimitReported("allowed", Reset, 1, "five_hour", true));

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.NotNull(result.RetryAt);
        Assert.Single(harness.Launches);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public async Task Unread_result_is_only_paid_for_after_new_work(bool reads, int launches)
    {
        var time = new ManualTimeProvider();
        var soon = time.GetUtcNow().AddMinutes(1);
        var later = time.GetUtcNow().AddHours(1);
        var harness = Harness(apiKey: "sk-test-key", time: time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Tasks(1), Result("ich warte"), Raw(LimitLine("rejected", soon), TasksLine(0)), Hang)
            .Script(Init("s1"), reads ? Accept : WaitInput, Limit("rejected", later), Hang)
            .Script(Init("s1"), Accept, Result("bezahlt"));

        // The first limit ends at once, so the same account goes on
        var run = harness.Runner.RunAsync(harness.Run.Launch(), "Arbeite", claudeEvent =>
        {
            if (claudeEvent is LimitReported limit && limit.ResetsAt == soon)
            {
                time.Advance(TimeSpan.FromMinutes(2));
            }
        }, Token);
        var result = await run.WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, later), (result.Outcome, result.RetryAt));
        Assert.Equal(launches, harness.Launches.Count);
        Assert.Equal(reads, harness.Launches[^1].ApiKey is not null);
        Assert.Single(harness.Launches.Select(launch => launch.ConfigDirectory).Distinct());
    }

    [Fact]
    public async Task Guess_of_a_full_account_never_starts_the_paid_run()
    {
        var time = new ManualTimeProvider();
        var harness = Harness("sk-test-key", time: time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, ResultWithStatus("voll", 429), Hang).Script(Init("s1"), Accept, Result("bezahlt"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(time.GetUtcNow().AddMinutes(15), result.RetryAt);
        Assert.Null(Assert.Single(harness.Launches).ApiKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Limit_event_behind_a_refusal_still_leads_to_the_paid_run(bool inOneWrite)
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        string[] refused = inOneWrite
            ? [Raw(ResultWithStatusLine("voll", 429), LimitLine("rejected", Reset))]
            : [ResultWithStatus("voll", 429), """{"sleepMs":200}""", Limit("rejected", Reset)];
        harness.Script([Init("s1"), Accept, .. refused, Hang]).Script(Init("s1"), Accept, Result("bezahlt"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal("bezahlt", result.Text);
        Assert.NotNull(harness.Launches[^1].ApiKey);
    }

    [Fact]
    public async Task Result_right_behind_the_limit_ends_the_run_without_paying()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Raw(LimitLine("rejected", Reset), ResultLine("fertig")), Hang).Script(Init("s1"), Accept, Result("bezahlt"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal("fertig", result.Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Failed_turn_right_behind_the_limit_still_needs_another_process()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Raw(LimitLine("rejected", Reset), ResultLine("Limit erreicht", isError: true)), Hang)
            .Script(Init("s1"), Accept, Result("bezahlt"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal("bezahlt", result.Text);
        Assert.Equal(2, harness.Launches.Count);
    }

    [Fact]
    public async Task Busy_account_parks_without_a_time_and_without_paying()
    {
        var harness = Harness(apiKey: "sk-test-key", maxParallel: 1);
        using var other = harness.Account.TryLease();

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, "Das Konto ist belegt."), (result.Outcome, result.Text));
        Assert.Null(result.RetryAt);
        Assert.Empty(harness.Launches);
    }

    [Fact]
    public async Task Api_run_that_does_not_start_parks()
    {
        var harness = Harness(apiKey: "sk-test-key");
        var transcript = harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang);
        harness.BeforeStart = index => index == 1 ? throw new IOException("start failed") : Task.CompletedTask;

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal("s1", result.SessionId);
        Assert.Equal(transcript, result.TranscriptPath);
        Assert.Equal(Reset, result.RetryAt);
        Assert.Contains("Abschlusslauf", result.Text);
        Assert.Contains(nameof(IOException), result.Text);
        Assert.Equal(0, harness.Account.StatusFor().Running);
    }

    [Fact]
    public async Task Cancellation_that_is_not_the_callers_parks_the_api_run()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang);
        harness.BeforeStart = index => index == 1 ? throw new OperationCanceledException() : Task.CompletedTask;

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Contains(nameof(OperationCanceledException), result.Text);
    }

    [Fact]
    public async Task Unreadable_key_parks()
    {
        var harness = Harness(store: new ThrowingKeyStore());
        var transcript = harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(transcript, result.TranscriptPath);
        Assert.Equal(Reset, result.RetryAt);
        Assert.Contains("Schlüssel", result.Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Template_with_an_api_key_is_refused()
    {
        var harness = Harness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.RunAsync(template: harness.Run.Launch() with { ApiKey = "sk-test-key" }));

        Assert.Empty(harness.Launches);
    }

    [Fact]
    public async Task Unusable_error_in_the_api_run_ends_it()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Unusable("authentication_failed"), Hang);

        var result = await harness.RunAsync().WaitAsync(TimeSpan.FromSeconds(15), Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(2, harness.Launches.Count);
        Assert.Contains("abgewiesen (nicht angemeldet)", result.Text);
    }

    [Fact]
    public async Task Refused_key_is_named_in_the_text()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, ResultWithStatus("API Error: 401", 401), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Contains("abgewiesen (nicht angemeldet)", result.Text);
    }

    [Fact]
    public async Task No_text_delta_leaves_the_process_with_the_key()
    {
        var harness = Harness(apiKey: Key);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, TextDelta("vorher"), Limit("rejected", Reset), Hang)
            .Script(Init("s1"), Accept, TextDelta(Key[..8]), TextDelta(Key[8..]), Result("fertig"));

        await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal("vorher", string.Concat(harness.Events.OfType<TextDelta>().Select(delta => delta.Text)));
    }

    [Fact]
    public async Task Key_printed_by_a_tool_stays_out_of_events_and_text()
    {
        var harness = Harness(apiKey: Key);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang)
            .Script(Init("s1"), Accept, ToolUse("Bash", new { command = $"echo {Key}" }), ToolResult($"ANTHROPIC_API_KEY={Key}"), Result($"env: {Key}"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal("env: [entfernt]", result.Text);
        Assert.DoesNotContain(Key, string.Join("\n", harness.Events));
        Assert.Contains(harness.Events, claudeEvent => claudeEvent is TurnEnded { Result: "env: [entfernt]" });
    }

    [Fact]
    public async Task Key_in_json_escaped_form_stays_out_of_events()
    {
        const string escaped = "sk-ant-\"quoted\"-key";
        var harness = Harness(apiKey: escaped);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang)
            .Script(Init("s1"), Accept, ToolResult($"key={escaped}"), Result($"env: {escaped}"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.DoesNotContain(escaped, result.Text + string.Join("\n", harness.Events));
    }

    [Fact]
    public async Task Key_stays_out_of_the_text_when_the_api_run_ends_without_a_result()
    {
        var harness = Harness(apiKey: Key);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Crash);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.DoesNotContain(Key, result.Text);
    }
}
