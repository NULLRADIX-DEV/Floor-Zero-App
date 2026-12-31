using FloorZero.Core;
using FloorZero.Core.Sessions;
using FloorZero.Engine.Accounts;
using FloorZero.Host.Commands;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class ResumeCommandTests : IAsyncDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    private HostWorld _world = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_world is not null)
        {
            await _world.DisposeAsync();
        }
    }

    [Fact]
    public async Task Nothing_to_resume_says_so()
    {
        await StartAsync();

        Assert.Equal(0, await ResumeAsync());

        Assert.Contains("Nichts fortzusetzen.", _world.Output);
    }

    [Fact]
    public async Task Killed_run_is_resumed_with_same_claude_session()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync();
        Finishes();

        Assert.Equal(0, await ResumeAsync());

        var launch = Assert.Single(_world.Launches);
        Assert.EndsWith($"{HostWorld.ClaudeSessionId}.jsonl", launch.ResumeFrom);
        Assert.Equal((await _world.SessionAsync(id)).WorkFolder, launch.WorkingDirectory);
        Assert.Equal([SessionRunner.ContinueMessage], _world.Inputs());
        Assert.Equal("ended", (await _world.SessionAsync(id)).State);
    }

    [Fact]
    public async Task Session_of_other_device_is_not_resumed()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(device: Guid.NewGuid());

        Assert.Equal(0, await ResumeAsync());

        Assert.Empty(_world.Launches);
        Assert.Equal("running", (await _world.SessionAsync(id)).State);
    }

    [Fact]
    public async Task Session_finished_meanwhile_is_not_parked_again()
    {
        await StartAsync();
        await _world.SeedSessionAsync();
        var second = await _world.SeedSessionAsync();
        _world.OnStart = _ => _world.ExecuteAsync($"UPDATE sessions SET state = 'ended' WHERE id = {HostWorld.Hex(second)}");
        _world.Script(Init(HostWorld.ClaudeSessionId), Rejected(), Hang);

        Assert.Equal(3, await ResumeAsync());

        Assert.Single(_world.Launches);
        Assert.Equal("ended", (await _world.SessionAsync(second)).State);
    }

    [Fact]
    public async Task Broken_session_file_stops_only_its_own_session()
    {
        await StartAsync();
        var broken = await _world.SeedSessionAsync();
        var healthy = await _world.SeedSessionAsync();
        Directory.CreateDirectory(FloorZeroPaths.Sessions);
        await File.WriteAllTextAsync(Path.Combine(FloorZeroPaths.Sessions, $"{broken:N}.json"), "{ half", Token);
        Finishes();

        Assert.Equal(1, await ResumeAsync());

        Assert.Equal("ended", (await _world.SessionAsync(healthy)).State);
        Assert.Contains($"Sitzung {broken}", _world.Output);
        Assert.Contains("nicht lesbar", _world.Output);
    }

    [Fact]
    public async Task Parked_session_whose_approvals_could_not_be_read_does_not_run_again()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked);
        SessionFile.Open(id).KeepEnding(new StoredEnding(SessionEnding.AwaitingCeo, null));

        Assert.Equal(0, await ResumeAsync());

        Assert.Empty(_world.Launches);
        Assert.Equal("ended", (await _world.SessionAsync(id)).State);
    }

    [Fact]
    public async Task Release_ends_a_session_that_never_started()
    {
        await StartAsync();
        var id = Guid.CreateVersion7();
        Assert.True(await _world.Sessions().CreateAsync(id, "desk", "haiku", null, ["der Auftrag"], Token));
        Assert.Equal(3, await ResumeAsync());
        Assert.Contains($"floorzero release {id}", _world.Output);
        var output = new StringWriter();

        Assert.Equal(0, await new ReleaseCommand(_world.Sessions(), output).RunAsync(id.ToString(), Token));

        Assert.Contains("der Auftrag", output.ToString());
        Assert.Equal(0, await ResumeAsync());
        Assert.Empty(_world.Launches);
    }

    [Fact]
    public async Task Release_knows_a_hold_only_the_file_has()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync();
        SessionFile.Open(id).KeepEnding(new StoredEnding(SessionEnding.Held, "Nur in der Datei."));
        var output = new StringWriter();

        Assert.Equal(0, await new ReleaseCommand(_world.Sessions(), output).RunAsync(id.ToString(), Token));

        Assert.Contains("Nur in der Datei.", output.ToString());
        Finishes();
        Assert.Equal(0, await ResumeAsync());
        Assert.Single(_world.Launches);
    }

    [Fact]
    public async Task Ended_session_leaves_no_file()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync();
        Finishes();

        Assert.Equal(0, await ResumeAsync());

        Assert.Empty(Directory.GetFiles(FloorZeroPaths.Sessions, $"{id:N}.*"));
    }

    [Fact]
    public async Task Two_resumes_start_one_session()
    {
        await StartAsync();
        await _world.SeedSessionAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, """{"sleepMs":1500}""", Result("fertig"));

        var codes = await Task.WhenAll(ResumeAsync(), ResumeAsync());

        Assert.Equal([0, 0], codes);
        Assert.Single(_world.Launches);
    }

    [Fact]
    public async Task Undelivered_messages_come_first_and_once()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked, pending: ["eins", "zwei"]);
        Finishes();

        Assert.Equal(0, await ResumeAsync());

        Assert.Equal([$"eins\n\nzwei\n\n{SessionRunner.ContinueMessage}"], _world.Inputs());
        Assert.Null((await _world.SessionAsync(id)).Pending);
    }

    [Fact]
    public async Task Messages_nobody_read_stay_for_the_next_resume()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(pending: ["eins"]);
        _world.Script(Init(HostWorld.ClaudeSessionId), Rejected(), Hang);

        Assert.Equal(3, await ResumeAsync());

        var session = await _world.SessionAsync(id);
        Assert.Equal(("parked", (string?)null, """["eins"]"""), (session.State, session.HoldReason, session.Pending));
        Assert.Contains("floorzero resume", _world.Output);
    }

    [Fact]
    public async Task Held_session_stays_and_says_why()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked, holdReason: "Ein Grund von früher.");

        Assert.Equal(3, await ResumeAsync());

        Assert.Empty(_world.Launches);
        Assert.Contains("Ein Grund von früher.", _world.Output);
        Assert.Equal("parked", (await _world.SessionAsync(id)).State);
    }

    [Fact]
    public async Task Missing_worktree_is_decided_again_at_every_resume()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync();
        await TestRepo.RunAsync(_world.Repo, "worktree", "remove", "--force", (await _world.SessionAsync(id)).WorkFolder);

        Assert.Equal(3, await ResumeAsync());

        var session = await _world.SessionAsync(id);
        Assert.Equal(("parked", (string?)null), (session.State, session.HoldReason));
        Assert.Contains("Arbeitsordner", _world.Output);

        var branch = $"floorzero/{id.ToString("N")[^8..]}";
        await TestRepo.RunAsync(_world.Repo, "worktree", "add", session.WorkFolder, branch);
        Finishes();
        Assert.Equal(0, await ResumeAsync());
    }

    [Fact]
    public async Task Held_session_is_freed_by_release()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked, holdReason: "Ein Grund von früher.");
        var output = new StringWriter();
        var release = new ReleaseCommand(_world.Sessions(), output);

        Assert.Equal(0, await release.RunAsync(id.ToString(), Token));

        Assert.Contains("Ein Grund von früher.", output.ToString());
        Assert.Equal(1, await release.RunAsync(id.ToString(), Token));
        Assert.Equal(1, await release.RunAsync("nothing", Token));
        Finishes();
        Assert.Equal(0, await ResumeAsync());
        Assert.Single(_world.Launches);
    }

    [Fact]
    public async Task Full_account_starts_no_second_session()
    {
        await StartAsync();
        await _world.SeedSessionAsync();
        var second = await _world.SeedSessionAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Rejected(), Hang);

        Assert.Equal(3, await ResumeAsync());

        Assert.Single(_world.Launches);
        Assert.Equal("parked", (await _world.SessionAsync(second)).State);
        Assert.Contains("das Konto ist voll oder belegt", _world.Output);
    }

    [Fact]
    public async Task Resumed_session_is_running_while_claude_works()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked);
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Mark, """{"sleepMs":1000}""", Result("fertig"));
        var resume = ResumeAsync();
        await _world.WaitForLogAsync("mark");

        Assert.Equal("running", (await _world.SessionAsync(id)).State);
        Assert.Equal(0, await resume);
    }

    [Fact]
    public async Task Model_and_budget_of_the_run_are_used_again()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked);
        await _world.ExecuteAsync($"UPDATE sessions SET model = 'opus', max_budget_usd = 0.25 WHERE id = {HostWorld.Hex(id)}");
        Finishes();

        await new ResumeCommand(_world.Context).RunAsync(new ModelOptions(), Token).WaitAsync(Limit, Token);

        var launch = Assert.Single(_world.Launches);
        Assert.Equal(("opus", (decimal?)0.25m), (launch.Model, launch.MaxBudgetUsd));
    }

    [Fact]
    public async Task Options_of_resume_win()
    {
        await StartAsync();
        await _world.SeedSessionAsync(SessionState.Parked);
        Finishes();

        await new ResumeCommand(_world.Context).RunAsync(new ModelOptions("sonnet", 0.1m), Token).WaitAsync(Limit, Token);

        var launch = Assert.Single(_world.Launches);
        Assert.Equal(("sonnet", (decimal?)0.1m), (launch.Model, launch.MaxBudgetUsd));
    }

    [Fact]
    public async Task Error_before_claude_starts_keeps_the_messages()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked, pending: ["eins"]);
        await _world.ExecuteAsync("RENAME TABLE approvals TO approvals_away");

        Assert.Equal(1, await ResumeAsync());

        Assert.Equal("""["eins"]""", (await _world.SessionAsync(id)).Pending);
    }

    [Fact]
    public async Task Foreign_hook_that_came_later_parks_the_session_until_it_is_gone()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync();
        var claude = Directory.CreateDirectory(Path.Combine((await _world.SessionAsync(id)).WorkFolder, ".claude")).FullName;
        var settings = Path.Combine(claude, "settings.local.json");
        await File.WriteAllTextAsync(settings, """{"hooks":{"PermissionRequest":[]}}""", Token);

        Assert.Equal(3, await ResumeAsync());

        Assert.Empty(_world.Launches);
        Assert.Contains("PermissionRequest", _world.Output);
        Assert.Equal("parked", (await _world.SessionAsync(id)).State);

        File.Delete(settings);
        Finishes();
        Assert.Equal(0, await ResumeAsync());
    }

    [Fact]
    public async Task Cost_of_turns_is_added_across_a_resume()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, CostlyResult("eins", 0.02m));
        Assert.Equal(0, await _world.RunAsync().WaitAsync(Limit, Token));
        // As after a kill: running, and no ending noted
        await _world.ExecuteAsync("UPDATE sessions SET state = 'running'");
        SessionFile.Open(await _world.OnlySessionAsync()).KeepEnding(null);
        Transcripts.Write(_world.Context.Settings.Account, HostWorld.ClaudeSessionId);
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, CostlyResult("zwei", 0.03m));

        Assert.Equal(0, await ResumeAsync());

        Assert.Equal(0.05m, Assert.Single(await _world.QueryAsync<decimal>("SELECT SUM(cost_usd) FROM `usage`")));
        Assert.Contains("0.05 USD", _world.Output);
    }

    [Theory]
    [InlineData(true, "zugestimmt")]
    [InlineData(false, "abgelehnt")]
    public async Task Decision_comes_first_on_resume(bool granted, string answer)
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked, pending: ["eins"]);
        await DecideAsync(id, granted);
        Finishes();

        Assert.Equal(0, await ResumeAsync());

        var told = Assert.Single(_world.Inputs());
        Assert.Contains(answer, told);
        Assert.Contains("Bash: rm -rf build", told);
        Assert.EndsWith($"\n\neins\n\n{SessionRunner.ContinueMessage}", told);
        Assert.Empty(await _world.Approvals.ListUntoldAsync(id, Token));
    }

    [Fact]
    public async Task Open_approval_keeps_a_parked_session_waiting()
    {
        await StartAsync();
        var id = await _world.SeedSessionAsync(SessionState.Parked);
        await _world.Approvals.AskAsync(id, new string('1', 64), "Bash: rm -rf build", [], Token);

        Assert.Equal(3, await ResumeAsync());

        Assert.Empty(_world.Launches);
        Assert.Contains("Wartet auf den CEO", _world.Output);
    }

    private async Task DecideAsync(Guid session, bool granted)
    {
        await _world.Approvals.AskAsync(session, new string('1', 64), "Bash: rm -rf build", [], Token);
        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, granted, Token);
    }

    private static string Rejected() => FakeClaudeScript.Limit("rejected", DateTimeOffset.UtcNow.AddHours(1));

    private void Finishes() => _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

    private Task<int> ResumeAsync() => _world.ResumeAsync().WaitAsync(Limit, Token);

    private async Task StartAsync() => _world = await HostWorld.CreateAsync();
}
