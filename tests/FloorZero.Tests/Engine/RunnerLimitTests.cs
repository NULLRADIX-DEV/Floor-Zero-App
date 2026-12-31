using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerLimitTests : RunnerTestBase
{
    [Fact]
    public async Task Cancel_at_the_limit_starts_no_paid_run()
    {
        var harness = Harness("sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Result("bezahlt"));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var run = harness.Runner.RunAsync(harness.Run.Launch(), "Los", claudeEvent =>
        {
            if (claudeEvent is LimitReported)
            {
                cancellation.Cancel();
            }
        }, cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit, Token));
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Too_many_requests_without_a_limit_event_park_for_fifteen_minutes()
    {
        var time = new ManualTimeProvider();
        var harness = Harness(time: time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, ResultWithStatus("voll", 429), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, time.GetUtcNow().AddMinutes(15)), (result.Outcome, result.RetryAt));
        Assert.Single(harness.Launches);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Limit_event_after_too_many_requests_wins_with_its_time(bool inOneWrite)
    {
        var reset = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds());
        var harness = Harness();
        harness.WriteTranscript("s1");
        string[] refused = inOneWrite
            ? [Raw(ResultWithStatusLine("voll", 429), LimitLine("rejected", reset))]
            : [ResultWithStatus("voll", 429), """{"sleepMs":200}""", Limit("rejected", reset)];
        harness.Script([Init("s1"), Accept, .. refused, Hang]);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, reset), (result.Outcome, result.RetryAt));
    }

    [Fact]
    public async Task Overloaded_service_keeps_the_account_and_fails_the_run()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, ResultWithStatus("zu viel los", 529));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Single(harness.Launches);
        Assert.False(harness.Account.StatusFor().Full);
    }

    [Fact]
    public async Task Crash_before_new_work_resumes_from_the_known_transcript()
    {
        var harness = Harness();
        var transcript = harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash).Script(Crash).Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal(transcript, harness.Launches[2].ResumeFrom);
    }

    [Fact]
    public async Task Resumed_transcript_is_kept_through_a_restart()
    {
        var harness = Harness();
        var transcript = OldTranscript(harness);
        harness.Script(Init("s1"), Accept, Crash).Script(Init("s1"), Accept, Result("fertig"));

        var result = await harness.RunAsync(template: harness.Run.Launch() with { ResumeFrom = transcript }).WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Equal(transcript, harness.Launches[1].ResumeFrom);
    }

    [Fact]
    public async Task Overage_seen_by_another_run_parks_this_one()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hang);
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        harness.Account.Report(new LimitReported("allowed", Reset, 1, "five_hour", true));

        var result = await run.WaitAsync(TimeSpan.FromSeconds(15), Token);
        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Start_just_before_an_overage_report_sends_nothing()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), WaitInput, Hang);
        harness.BeforeStart = index =>
        {
            if (index == 0)
            {
                harness.Account.Report(new LimitReported("allowed", Reset, 1, "five_hour", true));
            }

            return Task.CompletedTask;
        };

        var result = await harness.RunAsync().WaitAsync(TimeSpan.FromSeconds(15), Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.DoesNotContain(FakeClaudeLog.Read(harness.Run.LogPath), entry => entry.HasKind("input"));
    }

    [Fact]
    public async Task Unusable_account_seen_by_another_run_ends_this_one()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hang);
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        harness.Account.Report(new AccountUnusable("authentication_failed"));

        var result = await run.WaitAsync(TimeSpan.FromSeconds(15), Token);
        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Start_just_before_the_account_turns_unusable_sends_nothing()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), WaitInput, Hang);
        harness.BeforeStart = index =>
        {
            if (index == 0)
            {
                harness.Account.Report(new AccountUnusable("authentication_failed"));
            }

            return Task.CompletedTask;
        };

        var result = await harness.RunAsync().WaitAsync(TimeSpan.FromSeconds(15), Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.DoesNotContain(FakeClaudeLog.Read(harness.Run.LogPath), entry => entry.HasKind("input"));
    }

    [Fact]
    public async Task Limit_after_the_result_closes_the_account()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"), Limit("allowed", Reset, overage: true));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Contains(harness.Events, claudeEvent => claudeEvent is LimitReported { UsesOverage: true });
        Assert.True(harness.Account.StatusFor().Full);
    }

    [Fact]
    public async Task Second_window_queued_behind_the_first_reaches_the_account_and_the_listener()
    {
        var harness = Harness();
        var weekly = Reset.AddDays(3);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Raw(LimitLine("rejected", Reset), LimitLine("rejected", weekly, "seven_day")), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(weekly, result.RetryAt);
        Assert.Equal(2, harness.Events.Count(claudeEvent => claudeEvent is LimitReported));
    }

    [Fact]
    public async Task Message_accepted_while_the_process_is_stopped_counts_as_delivered()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Hold, AcceptHeldAfter(LimitLine("rejected", Reset)), Hang);
        var run = harness.RunAsync();
        await WaitForInputsAsync(harness, 1);

        await harness.Runner.SayAsync("Nachtrag", Token);

        var result = await run.WaitAsync(Limit, Token);
        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Empty(result.Undelivered);
    }

    [Fact]
    public async Task Api_error_401_ends_the_run_until_somebody_signs_in()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, ResultWithStatus("API Error: 401", 401), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.NotNull(harness.Account.StatusFor().Unusable);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Opus_run_parks_while_a_sonnet_run_goes_on()
    {
        var sonnet = Harness();
        var opus = Harness(sharing: sonnet);
        opus.WriteTranscript("s2");
        sonnet.Script(Init("s1"), Accept, Accept, Result("sonnet fertig"));
        opus.Script(Init("s2"), Accept, Limit("rejected", Reset, "seven_day_opus"), Hang);
        var staying = sonnet.RunAsync(template: sonnet.Run.Launch() with { Model = "sonnet" });
        await WaitForInputsAsync(sonnet, 1);

        var parked = await opus.RunAsync(template: opus.Run.Launch() with { Model = "opus" }).WaitAsync(Limit, Token);
        await sonnet.Runner.SayAsync("Nachtrag", Token);
        var stayed = await staying.WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, Reset), (parked.Outcome, parked.RetryAt));
        Assert.Equal("sonnet fertig", stayed.Text);
        Assert.Single(opus.Launches);
        Assert.Single(sonnet.Launches);
    }

    [Fact]
    public async Task Limit_of_another_model_does_not_stop_the_run()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset, "seven_day_opus"), """{"sleepMs":500}""", Result("fertig"));

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Finished, result.Outcome);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Paid_run_waits_for_the_reset_of_its_own_model()
    {
        var harness = Harness(apiKey: "sk-test-key");
        var sonnetReset = Reset.AddHours(1);
        harness.Account.Report(new LimitReported("rejected", sonnetReset, 1, "seven_day_sonnet"));
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset, "seven_day_opus"), Hang).Script(Init("s1"), Accept, Result("bezahlt"));

        var result = await harness.RunAsync(template: harness.Run.Launch() with { Model = "opus" }).WaitAsync(Limit, Token);

        Assert.Equal("bezahlt", result.Text);
        Assert.Equal(Reset, result.RetryAt);
        Assert.NotNull(harness.Launches[^1].ApiKey);
    }

    [Theory]
    [InlineData("opus", "seven_day_sonnet")]
    [InlineData("opus", "seven_day_haiku")]
    [InlineData("opusplan", "seven_day_sonnet")]
    [InlineData("default", "seven_day_opus")]
    public async Task Overage_of_another_model_parks_the_run(string model, string window)
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("allowed", Reset, window, overage: true), Hang);

        var result = await harness.RunAsync(template: harness.Run.Launch() with { Model = model }).WaitAsync(Limit, Token);

        Assert.Equal((RunOutcome.Parked, Reset), (result.Outcome, result.RetryAt));
        Assert.Single(harness.Launches);
    }

    [Theory]
    [InlineData("seven_day_sonnet")]
    [InlineData("seven_day_opus")]
    public async Task Overage_alone_never_starts_the_paid_run(string window)
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("allowed", Reset, window, overage: true), Hang).Script(Init("s1"), Accept, Result("bezahlt"));

        var result = await harness.RunAsync(template: harness.Run.Launch() with { Model = "opus" }).WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Null(Assert.Single(harness.Launches).ApiKey);
    }

    [Theory]
    [InlineData(null, 2, "Das Konto würde jetzt extra kosten. Es ruht bis 16:00.")]
    [InlineData("sk-test-key", 2, "Das Konto würde jetzt extra kosten. Es ruht bis 16:00. Der API-Schlüssel wird dafür nicht benutzt.")]
    [InlineData(null, 24, "Das Konto würde jetzt extra kosten. Es ruht bis 31.12. 14:00.")]
    public async Task Parked_run_says_that_the_account_would_cost_extra(string? key, int hours, string text)
    {
        var time = new ManualTimeProvider();
        var harness = Harness(key, time: time);
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("allowed", time.GetUtcNow().AddHours(hours), overage: true), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Equal(text, result.Text);
        Assert.Single(harness.Launches);
    }

    [Fact]
    public async Task Parked_run_without_extra_cost_says_nothing_about_it()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang);

        var result = await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal("Das Konto ist voll und es ist kein API-Schlüssel hinterlegt.", result.Text);
    }

    [Fact]
    public async Task Refusal_of_a_model_parks_although_another_model_is_full()
    {
        var harness = Harness();
        harness.Account.Report(new LimitReported("rejected", Reset, 1, "seven_day_opus"));
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, ResultWithStatus("voll", 429), Hang);

        var result = await harness.RunAsync(template: harness.Run.Launch() with { Model = "sonnet" }).WaitAsync(Limit, Token);

        Assert.Equal(RunOutcome.Parked, result.Outcome);
        Assert.Single(harness.Launches);
    }

    // Lies elsewhere, so it is not found by looking for it
    private static string OldTranscript(RunnerHarness harness)
    {
        var path = Path.Combine(harness.Run.Folder, "old.jsonl");
        File.WriteAllText(path, "{}");
        return path;
    }

    [Fact]
    public async Task First_process_resumes_from_the_template()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync(template: harness.Run.Launch() with { ResumeFrom = "old.jsonl" }).WaitAsync(Limit, Token);

        Assert.Equal("old.jsonl", harness.Launches[0].ResumeFrom);
    }

    [Fact]
    public async Task Restart_before_any_work_resumes_from_the_template_again()
    {
        var harness = Harness();
        harness.Script(Crash).Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync(template: harness.Run.Launch() with { ResumeFrom = "old.jsonl" }).WaitAsync(Limit, Token);

        Assert.Equal("old.jsonl", harness.Launches[1].ResumeFrom);
    }

    [Fact]
    public async Task Restart_before_any_work_gets_no_continue_text()
    {
        var harness = Harness();
        var transcript = OldTranscript(harness);
        harness.Script(Init("s1"), WaitInput, Crash).Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync(template: harness.Run.Launch() with { ResumeFrom = transcript }).WaitAsync(Limit, Token);

        Assert.Equal(["Arbeite"], (await harness.MessagesPerProcessAsync(2))[1]);
    }

    [Fact]
    public async Task Messages_go_out_with_the_next_priority()
    {
        var harness = Harness();
        harness.Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync().WaitAsync(Limit, Token);

        var input = FakeClaudeLog.Read(harness.Run.LogPath).First(entry => entry.HasKind("input"));
        Assert.Contains("\"priority\":\"next\"", input.GetProperty("line").GetString());
    }

    [Fact]
    public async Task Limit_event_stops_the_process_without_waiting_for_a_grace_period()
    {
        var harness = Harness("sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Limit("rejected", Reset), Hang).Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync().WaitAsync(Limit, Token);

        var gap = harness.LaunchTimes[1] - harness.FirstLimitAt!.Value;
        Assert.True(gap < TimeSpan.FromSeconds(4), $"The stop took {gap}");
    }
}
