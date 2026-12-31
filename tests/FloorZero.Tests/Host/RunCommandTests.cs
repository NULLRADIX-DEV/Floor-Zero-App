using Dapper;
using System.Text.Json;
using FloorZero.Core;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Engine.Accounts;
using FloorZero.Engine.Claude;
using FloorZero.Host;
using FloorZero.Host.Guarding;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class RunCommandTests : IAsyncDisposable
{
    private const string Held = "gh repo delete acme/tool --yes";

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
    public async Task Run_writes_events_and_commits_in_worktree()
    {
        await StartAsync();
        Work();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(0, await RunAsync());

        var session = await _world.SessionAsync();
        Assert.Equal(("ended", (string?)null), (session.State, session.Pending));
        Assert.StartsWith(FloorZeroPaths.Worktrees, session.WorkFolder);
        Assert.Contains("work.txt", await TestRepo.RunAsync(session.WorkFolder, "show", "--name-only", "--format=", "HEAD"));
        Assert.Contains("turn", await _world.QueryAsync<string>("SELECT kind FROM events"));
        Assert.Equal("desk", Assert.Single(await _world.QueryAsync<string>("SELECT name FROM devices")));
        var launch = Assert.Single(_world.Launches);
        Assert.Equal(session.WorkFolder, launch.WorkingDirectory);
        Assert.Matches("^http://127\\.0\\.0\\.1:[0-9]+$", launch.Environment["FLOORZERO_GUARD_URL"]);
        Assert.Equal(0.5m, launch.MaxBudgetUsd);
        Assert.Equal(["Arbeite"], _world.Inputs());
    }

    [Fact]
    public async Task Normal_run_does_not_speak_of_a_lost_guard()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(0, await RunAsync());

        Assert.DoesNotContain("nicht mehr erreichbar", _world.Output);
    }

    [Fact]
    public async Task Failed_run_can_be_resumed()
    {
        await StartAsync();
        for (var process = 0; process < 4; process++)
        {
            _world.Script(Crash);
        }

        Assert.Equal(1, await RunAsync());

        var session = await _world.SessionAsync();
        Assert.Equal("parked", session.State);
        Assert.Contains("floorzero resume", _world.Output);
    }

    [Fact]
    public async Task Approvals_that_cannot_be_read_park_the_session()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Mark, """{"sleepMs":800}""", Result("fertig"));
        var run = RunAsync();
        await _world.WaitForLogAsync("mark");

        await _world.ExecuteAsync("RENAME TABLE approvals TO approvals_away");

        Assert.Equal(3, await run);
        Assert.Equal("parked", (await _world.SessionAsync()).State);
    }

    [Fact]
    public async Task Work_that_cannot_be_saved_does_not_finish_the_session()
    {
        await StartAsync();
        _world.OnStart = async launch =>
        {
            // git cannot add a file whose required filter fails
            await TestRepo.RunAsync(launch.WorkingDirectory, "config", "filter.broken.clean", "exit 1");
            await TestRepo.RunAsync(launch.WorkingDirectory, "config", "filter.broken.required", "true");
            await File.WriteAllTextAsync(Path.Combine(launch.WorkingDirectory, ".gitattributes"), "*.txt filter=broken\n", Token);
            await File.WriteAllTextAsync(Path.Combine(launch.WorkingDirectory, "work.txt"), "x", Token);
        };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(1, await RunAsync());

        Assert.Equal("parked", (await _world.SessionAsync()).State);
        Assert.Contains("nicht sichern", _world.Output);
    }

    [Fact]
    public async Task Blocked_repo_never_starts_claude()
    {
        await StartAsync(database: false);
        _world.Change(settings => settings with { Blocked = [_world.Repo] });

        var failure = await Assert.ThrowsAsync<HostException>(() => RunAsync());

        Assert.Contains("gesperrt", failure.Message);
        Assert.Empty(_world.Launches);
        Assert.False(Directory.Exists(FloorZeroPaths.Worktrees));
    }

    [Fact]
    public async Task Second_policy_check_removes_worktree()
    {
        await StartAsync();
        _world.Change(settings => settings with { Blocked = ["blocked.example.org"] });
        await TestRepo.CommitFileAsync(
            _world.Repo, ".gitmodules", "[submodule \"a\"]\n\tpath = a\n\turl = https://blocked.example.org/acme/a.git\n", "add module");
        File.Delete(Path.Combine(_world.Repo, ".gitmodules"));

        var failure = await Assert.ThrowsAsync<HostException>(() => RunAsync());

        Assert.Contains("blocked.example.org", failure.Message);
        await AssertNothingLeftAsync();
    }

    [Fact]
    public async Task Foreign_hook_on_the_branch_removes_the_worktree()
    {
        await StartAsync();
        Directory.CreateDirectory(Path.Combine(_world.Repo, ".claude"));
        await TestRepo.CommitFileAsync(_world.Repo, ".claude/settings.json", """{"hooks":{"PermissionRequest":[]}}""", "add settings");

        var failure = await Assert.ThrowsAsync<HostException>(() => RunAsync());

        Assert.Contains("PermissionRequest", failure.Message);
        await AssertNothingLeftAsync();
    }

    [Fact]
    public async Task Missing_company_stops_with_the_setup_hint()
    {
        await StartAsync();
        _world.Change(settings => settings with { CompanyId = Guid.NewGuid() });

        var failure = await Assert.ThrowsAsync<HostException>(() => RunAsync());

        Assert.Contains("floorzero setup", failure.Message);
        Assert.Empty(_world.Launches);
    }

    [Fact]
    public async Task Tag_with_the_name_of_the_base_is_ignored()
    {
        await StartAsync();
        await TestRepo.RunAsync(_world.Repo, "tag", "main");
        await TestRepo.CommitFileAsync(_world.Repo, "newer.txt", "new", "add newer file");
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(0, await RunAsync());

        Assert.True(File.Exists(Path.Combine((await _world.SessionAsync()).WorkFolder, "newer.txt")));
    }

    [Fact]
    public async Task Tool_without_the_guard_stops_the_session()
    {
        await StartAsync();
        Work();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, ToolUse("Bash", new { command = "ls" }), ToolDone("t1"), Hang);

        Assert.Equal(3, await RunAsync());

        var session = await _world.SessionAsync();
        Assert.Equal("parked", session.State);
        Assert.Contains("ohne den Wächter", session.HoldReason);
        Assert.Contains("ohne den Wächter", _world.Output);
        Assert.Contains("wird gesichert", _world.Output);
        Assert.Contains($"floorzero release {await _world.OnlySessionAsync()}", _world.Output);
        Assert.Contains("work.txt", await TestRepo.RunAsync(session.WorkFolder, "show", "--name-only", "--format=", "HEAD"));
    }

    [Fact]
    public async Task Hook_file_that_appears_stops_the_session_at_the_next_call()
    {
        await StartAsync();
        _world.OnStart = AddHookAsync;
        var call = new { command = "ls" };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, ToolUse("Bash", call), Hook(GuardProgram.Before, "t1", "Bash", call), Hang);

        Assert.Equal(3, await RunAsync().WaitAsync(Limit, Token));

        await AssertStoppedForHookAsync();
    }

    // Asked at the decider, the stop of the run may cut off the answer on its way to claude
    [Fact]
    public async Task Call_that_meets_a_new_hook_file_is_denied()
    {
        await StartAsync();
        GuardDecider? decider = null;
        _world.Context = _world.Context with
        {
            StartEndpoint = (sessions, given, ct) => GuardEndpoint.StartAsync(sessions, decider = given, ct),
        };
        GuardDecision? decision = null;
        _world.OnStart = async launch =>
        {
            await AddHookAsync(launch);
            var folder = launch.WorkingDirectory;
            var call = new ToolRequest("claude-1", "Bash", JsonSerializer.SerializeToElement(new { command = "ls" }), folder);
            var scope = GuardScopes.For(folder, _world.Context.GuardProgram, _world.Context.Settings);
            decision = await decider!.DecideAsync(Guid.NewGuid(), call, scope, HookStage.PreToolUse, Token);
        };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Hang);

        Assert.Equal(3, await RunAsync().WaitAsync(Limit, Token));

        Assert.Equal(Verdict.Deny, decision!.Verdict);
        await AssertStoppedForHookAsync();
    }

    [Fact]
    public async Task Unreadable_claude_file_refuses_the_next_start_without_holding_the_session()
    {
        await StartAsync();
        Transcripts.Write(_world.Context.Settings.Account, HostWorld.ClaudeSessionId);
        _world.OnStart = async launch =>
        {
            var folder = Directory.CreateDirectory(Path.Combine(launch.WorkingDirectory, ".claude")).FullName;
            await File.WriteAllTextAsync(Path.Combine(folder, "settings.json"), "{", Token);
        };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Crash)
            .Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.NotEqual(0, await RunAsync().WaitAsync(Limit, Token));

        Assert.Single(_world.Launches);
        var session = await _world.SessionAsync();
        Assert.Equal(("parked", (string?)null), (session.State, session.HoldReason));
        Assert.Contains("settings.json", _world.Output);
    }

    [Fact]
    public async Task Hook_file_that_appears_keeps_the_next_process_from_starting()
    {
        await StartAsync();
        Transcripts.Write(_world.Context.Settings.Account, HostWorld.ClaudeSessionId);
        _world.OnStart = AddHookAsync;
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Crash)
            .Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(3, await RunAsync().WaitAsync(Limit, Token));

        Assert.Single(_world.Launches);
        await AssertStoppedForHookAsync();
    }

    private static async Task AddHookAsync(ClaudeLaunch launch)
    {
        var folder = Directory.CreateDirectory(Path.Combine(launch.WorkingDirectory, ".claude")).FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, "settings.local.json"), """{"hooks":{"PermissionRequest":[]}}""", Token);
    }

    private async Task AssertStoppedForHookAsync()
    {
        var session = await _world.SessionAsync();
        Assert.Equal("parked", session.State);
        Assert.Contains("PermissionRequest", session.HoldReason);
        Assert.Contains("angehalten", _world.Output);
    }

    [Fact]
    public async Task Denied_tool_does_not_stop_the_session()
    {
        await StartAsync();
        _world.Script(
            Init(HostWorld.ClaudeSessionId), Accept, ToolUse("Bash", new { command = "ls" }), ToolDone("t1", byHook: false, isError: true),
            Result("fertig"));

        Assert.Equal(0, await RunAsync());
    }

    [Fact]
    public async Task Allowed_call_goes_the_whole_way_through_the_guard()
    {
        await StartAsync();
        var call = new { command = "ls" };
        _world.Script(
            Init(HostWorld.ClaudeSessionId), Accept, ToolUse("Bash", call), Hook(GuardProgram.Before, "t1", "Bash", call),
            Hook(GuardProgram.Permission, "t1", "Bash", call), ToolDone("t1"), Result("fertig"));

        Assert.Equal(0, await RunAsync());

        Assert.Equal(["ask", "allow"], HookAnswers());
    }

    [Fact]
    public async Task Powershell_call_of_a_session_is_read_by_its_guard()
    {
        await StartAsync();
        var call = new { command = "Get-ChildItem" };
        _world.Script(
            Init(HostWorld.ClaudeSessionId), Accept, ToolUse("PowerShell", call), Hook(GuardProgram.Before, "t1", "PowerShell", call),
            Hook(GuardProgram.Permission, "t1", "PowerShell", call), ToolDone("t1"), Result("fertig"));

        Assert.Equal(0, await RunAsync());

        Assert.Equal(["ask", "allow"], HookAnswers());
    }

    [Fact]
    public async Task Push_to_a_remote_added_during_the_run_is_stopped()
    {
        await StartAsync();
        _world.Change(settings => settings with { Blocked = ["blocked.example.org"] });
        _world.OnStart = launch => TestRepo.RunAsync(launch.WorkingDirectory, "remote", "add", "later", "https://blocked.example.org/acme/x.git");
        var call = new { command = "git push later HEAD" };
        _world.Script(
            Init(HostWorld.ClaudeSessionId), Accept, ToolUse("Bash", call), Hook(GuardProgram.Before, "t1", "Bash", call),
            ToolDone("t1", byHook: false, isError: true), Result("fertig"));

        Assert.Equal(0, await RunAsync());

        Assert.Equal(["deny"], HookAnswers());
    }

    [Fact]
    public async Task Granted_call_runs_once_and_is_held_the_next_time()
    {
        await StartAsync();
        _world.Script(
            [
                Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), Hold, AcceptHeld, .. Call("t2", byHook: true),
                .. HeldCall("t3"), Result("fertig"),
            ]);
        var run = RunAsync();
        await _world.WaitForLogAsync("hook", 2);

        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, true, Token);

        Assert.Equal(3, await run);
        Assert.Equal(["ask", "deny", "ask", "allow", "ask", "deny"], HookAnswers());
    }

    [Fact]
    public async Task Take_down_sends_the_costs_itself()
    {
        await StartAsync();
        // Frozen time: the background sender of the log never runs
        _world.Context = _world.Context with { Time = new ManualTimeProvider() };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, CostlyResult("fertig", 0.04m));

        Assert.Equal(0, await RunAsync());

        Assert.Contains("0.04 USD", _world.Output);
    }

    [Fact]
    public async Task Run_with_an_open_approval_is_parked()
    {
        await StartAsync();
        _world.Script([Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), Result("fertig")]);

        Assert.Equal(3, await RunAsync());

        var open = Assert.Single(await _world.Approvals.ListOpenAsync(Token));
        Assert.Contains(Held, open.Summary);
        Assert.Equal(("parked", (string?)null), ((await _world.SessionAsync()).State, (await _world.SessionAsync()).HoldReason));
        Assert.Contains("Wartet auf den CEO", _world.Output);
    }

    [Theory]
    [InlineData(true, "zugestimmt")]
    [InlineData(false, "abgelehnt")]
    public async Task Decision_reaches_a_running_session_once(bool granted, string answer)
    {
        await StartAsync();
        _world.Script([Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), Hold, """{"sleepMs":700}""", AcceptHeld, Result("fertig")]);
        var run = RunAsync();
        await _world.WaitForLogAsync("hook", 2);

        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, granted, Token);

        Assert.Equal(0, await run.WaitAsync(Limit, Token));
        var told = Assert.Single(_world.Inputs().Skip(1));
        Assert.Contains(answer, told);
        Assert.Contains(Held, told);
        Assert.Empty(await _world.Approvals.ListUntoldAsync((await _world.QueryAsync<Guid>("SELECT id FROM sessions"))[0], Token));
    }

    [Fact]
    public async Task Typed_line_nobody_read_is_sent_on_resume()
    {
        await StartAsync();
        _world.Context = _world.Context with { Input = new StringReader("merke Apfel\n") };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Hold, Mark, Hang);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = _world.RunAsync(ct: stop.Token);
        await _world.WaitForLogAsync("mark");
        var id = await _world.OnlySessionAsync();
        // The receipt of the order may still be on its way
        await HostWorld.WaitUntilAsync(() => SessionFile.Open(id).Unread.Select(line => line.Text).SequenceEqual(["merke Apfel"]));
        await stop.CancelAsync();
        await run.WaitAsync(Limit, Token);

        Transcripts.Write(_world.Context.Settings.Account, HostWorld.ClaudeSessionId);
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));
        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));

        Assert.Equal($"merke Apfel\n\n{SessionRunner.ContinueMessage}", _world.Inputs()[^1]);
        Assert.Empty(SessionFile.Open(id).Unread);
    }

    [Fact]
    public async Task Order_read_is_noted_while_the_run_goes_on()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Mark, Hang);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = _world.RunAsync(ct: stop.Token);
        await _world.WaitForLogAsync("mark");
        var id = await _world.OnlySessionAsync();

        await Wait.UntilAsync(
            async () => SessionFile.Open(id) is { ClaudeSessionId: HostWorld.ClaudeSessionId, Unread.Count: 0 }
                && (await _world.QueryAsync<string?>("SELECT claude_session_id FROM sessions"))[0] == HostWorld.ClaudeSessionId,
            TimeSpan.FromMilliseconds(20), TimeSpan.FromSeconds(60));
        await stop.CancelAsync();
        await run.WaitAsync(Limit, Token);
    }

    [Fact]
    public async Task Order_claude_never_read_is_given_again()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Mark, Hang);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = _world.RunAsync(ct: stop.Token);
        await _world.WaitForLogAsync("mark");
        Assert.Null((await _world.QueryAsync<string?>("SELECT claude_session_id FROM sessions"))[0]);
        await stop.CancelAsync();
        await run.WaitAsync(Limit, Token);
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));

        Assert.Null(_world.Launches[1].ResumeFrom);
        Assert.Equal("Arbeite", _world.Inputs()[^1]);
    }

    [Fact]
    public async Task Finished_session_is_not_run_again_after_the_database_was_away()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Mark, """{"sleepMs":800}""", CostlyResult("fertig", 0.04m));
        var run = RunAsync();
        await _world.WaitForLogAsync("mark");
        await _world.ExecuteAsync("RENAME TABLE sessions TO sessions_away");
        await run;
        await _world.ExecuteAsync("RENAME TABLE sessions_away TO sessions");
        Assert.Equal("running", (await _world.SessionAsync()).State);

        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));

        Assert.Single(_world.Launches);
        Assert.Equal("ended", (await _world.SessionAsync()).State);
        Assert.Equal(0.04m, Assert.Single(await _world.QueryAsync<decimal>("SELECT SUM(cost_usd) FROM `usage`")));
    }

    [Fact]
    public async Task Decision_nobody_read_parks_the_session()
    {
        await StartAsync();
        _world.Context = _world.Context with { ApprovalPoll = TimeSpan.FromHours(1) };
        _world.Script([Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), """{"sleepMs":1500}""", Result("fertig")]);
        var run = RunAsync();
        await _world.WaitForLogAsync("hook", 2);

        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, true, Token);

        Assert.Equal(3, await run);
        Assert.Equal("parked", (await _world.SessionAsync()).State);
    }

    [Fact]
    public async Task Decision_claude_did_not_read_is_not_stored_as_a_message()
    {
        await StartAsync();
        _world.Script([Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), Hold, Mark, Hang]);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = _world.RunAsync(ct: stop.Token);
        await _world.WaitForLogAsync("hook", 2);
        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, true, Token);
        await _world.WaitForLogAsync("mark");

        await stop.CancelAsync();
        await run.WaitAsync(Limit, Token);

        Assert.Null((await _world.SessionAsync()).Pending);
        Assert.Single(await _world.Approvals.ListUntoldAsync(await _world.OnlySessionAsync(), Token));
    }

    [Fact]
    public async Task Told_mark_is_written_before_the_session_ends()
    {
        await StartAsync();
        _world.Script([Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), Hold, Mark, """{"sleepMs":600}""", AcceptHeld, Result("fertig")]);
        var run = RunAsync();
        await _world.WaitForLogAsync("hook", 2);
        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, true, Token);
        await _world.WaitForLogAsync("mark");

        // A slow database holds the mark back
        await using var connection = await _world.Context.Database.OpenAsync(Token);
        await using var slow = await connection.BeginTransactionAsync(Token);
        await connection.ExecuteAsync("SELECT id FROM approvals FOR UPDATE", transaction: slow);
        await Task.Delay(TimeSpan.FromSeconds(3), Token);
        await slow.CommitAsync(Token);

        Assert.Equal(0, await run);
    }

    [Fact]
    public async Task Failed_look_for_decisions_does_not_end_the_looking()
    {
        await StartAsync();
        _world.Script([Init(HostWorld.ClaudeSessionId), Accept, .. HeldCall(), Accept, Result("fertig")]);
        var run = RunAsync();
        await _world.WaitForLogAsync("hook", 2);
        await _world.ExecuteAsync("RENAME TABLE approvals TO approvals_away");
        await Task.Delay(500, Token);
        await _world.ExecuteAsync("RENAME TABLE approvals_away TO approvals");

        await _world.Approvals.DecideAsync(Assert.Single(await _world.Approvals.ListOpenAsync(Token)).Id, true, Token);

        Assert.Equal(0, await run);
    }

    [Fact]
    public async Task Guard_is_closed_after_the_run()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));
        await RunAsync();
        var url = Assert.Single(_world.Launches).Environment["FLOORZERO_GUARD_URL"];

        await Assert.ThrowsAsync<HttpRequestException>(() => GuardClient.PostAsync(url, null, "{}"));
    }

    [Fact]
    public async Task Trouble_of_the_guard_is_shown()
    {
        await StartAsync();
        var call = new { command = Held };
        _world.Script(
            Init(HostWorld.ClaudeSessionId), Accept, Mark, """{"sleepMs":500}""", Hook(GuardProgram.Permission, "t1", "Bash", call),
            Result("fertig"));
        var run = RunAsync();
        await _world.WaitForLogAsync("mark");
        await _world.ExecuteAsync("RENAME TABLE approvals TO approvals_away");

        await run;

        Assert.Contains("Wächter:", _world.Output);
    }

    [Fact]
    public async Task Other_version_and_missing_costs_are_said()
    {
        await StartAsync();
        _world.Context = _world.Context with { VersionWarning = "Andere Version." };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        await RunAsync();

        Assert.Contains("Andere Version.", _world.Output);
        Assert.Contains("meldet keine Kosten", _world.Output);
    }

    [Fact]
    public async Task Unexpected_error_shows_no_foreign_text()
    {
        await StartAsync();
        _world.OnStart = _ => throw new InvalidOperationException("Password=hunter2");

        Assert.Equal(1, await RunAsync());

        Assert.DoesNotContain("hunter2", _world.Output);
        Assert.Contains("Bitte", _world.Output);
    }

    [Fact]
    public async Task Order_with_a_secret_is_said()
    {
        await StartAsync();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        await _world.RunAsync($"Nimm {TestSecret.GitHubToken()}").WaitAsync(Limit, Token);

        Assert.Contains("Geheimnis", _world.Output);
    }

    [Fact]
    public async Task Row_of_the_session_exists_before_the_worktree()
    {
        await StartAsync();
        var marker = Path.Combine(_world.Repo, "branching").Replace('\\', '/');
        var hook = Path.Combine(_world.Repo, ".git", "hooks", "reference-transaction");
        await File.WriteAllTextAsync(hook, $"#!/bin/sh\n[ -f '{marker}' ] && exit 0\ntouch '{marker}'\nsleep 3\n", Token);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));
        var run = RunAsync();
        await HostWorld.WaitUntilAsync(() => File.Exists(marker));

        Assert.Single(await _world.QueryAsync<Guid>("SELECT id FROM sessions"));
        Assert.Equal(0, await run);
    }

    [Fact]
    public async Task Lines_of_the_ceo_reach_claude()
    {
        await StartAsync();
        _world.Context = _world.Context with { Input = new StringReader("\nnoch die Tests\n") };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Accept, Result("fertig"));

        Assert.Equal(0, await RunAsync());

        Assert.Equal(["Arbeite", "noch die Tests"], _world.Inputs());
    }

    [Fact]
    public async Task Endpoint_stop_ends_the_run()
    {
        await StartAsync();
        GuardEndpoint? endpoint = null;
        _world.Context = _world.Context with
        {
            StartEndpoint = async (sessions, decider, ct) => endpoint = await GuardEndpoint.StartAsync(sessions, decider, ct),
        };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Mark, Hang);
        var run = RunAsync();
        await _world.WaitForLogAsync("mark");

        await endpoint!.DisposeAsync();

        Assert.Equal(1, await run.WaitAsync(Limit, Token));
        Assert.Equal("parked", (await _world.SessionAsync()).State);
        Assert.Contains("Wächter", _world.Output);
    }

    [Fact]
    public async Task Work_is_saved_after_an_error()
    {
        await StartAsync();
        _world.OnStart = async launch =>
        {
            await File.WriteAllTextAsync(Path.Combine(launch.WorkingDirectory, "work.txt"), "x", Token);
            throw new IOException("disk gone");
        };

        Assert.Equal(1, await RunAsync());

        var session = await _world.SessionAsync();
        Assert.Equal("parked", session.State);
        Assert.Contains("Arbeite", session.Pending);
        Assert.Contains("work.txt", await TestRepo.RunAsync(session.WorkFolder, "show", "--name-only", "--format=", "HEAD"));
    }

    [Fact]
    public async Task Crash_report_shows_what_claude_wrote_to_stderr()
    {
        await StartAsync();
        var token = TestSecret.GitHubToken();
        var complain = $$"""{"stderr":"kaputt {{token}}"}""";
        for (var process = 0; process < 4; process++)
        {
            _world.Script(complain, Crash);
        }

        Assert.Equal(1, await RunAsync());

        Assert.Contains("kaputt", _world.Output);
        Assert.DoesNotContain(token, _world.Output);
    }

    [Fact]
    public async Task Stop_in_the_middle_saves_the_work()
    {
        await StartAsync();
        Work();
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Mark, Hang);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = _world.RunAsync(ct: stop.Token);
        await _world.WaitForLogAsync("mark");

        await stop.CancelAsync();

        Assert.Equal(3, await run.WaitAsync(Limit, Token));
        var session = await _world.SessionAsync();
        Assert.Equal(("parked", (string?)null), (session.State, session.HoldReason));
        Assert.Contains("work.txt", await TestRepo.RunAsync(session.WorkFolder, "show", "--name-only", "--format=", "HEAD"));
    }

    [Fact]
    public async Task Database_lost_during_run_finishes_turn_and_sends_later()
    {
        await StartAsync();
        var writer = new FakeEventWriter { FailBeforeStoring = new IOException("connection lost") };
        _world.Context = _world.Context with { Events = writer };
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));

        Assert.Equal(0, await RunAsync());
        Assert.Empty(writer.Stored);
        Assert.Contains("Protokoll: Die Datenbank ist nicht erreichbar", _world.Output);

        writer.FailBeforeStoring = null;
        await using (var outbox = new EventOutbox(writer, FloorZeroPaths.Outbox, TimeProvider.System))
        {
            await outbox.FlushAsync(Token);
        }

        Assert.Contains(writer.Stored, stored => stored.Kind == "turn");
    }

    private Task<int> RunAsync() => _world.RunAsync().WaitAsync(Limit, Token);

    private async Task StartAsync(bool database = true) => _world = await HostWorld.CreateAsync(database);

    private void Work() => _world.OnStart = launch => File.WriteAllTextAsync(Path.Combine(launch.WorkingDirectory, "work.txt"), "x", Token);

    // The guard holds this call until the CEO decides
    private static string[] HeldCall(string toolUseId = "t1") => Call(toolUseId, byHook: false);

    private static string[] Call(string toolUseId, bool byHook)
    {
        var call = new { command = Held };
        return
        [
            ToolUse("Bash", call), Hook(GuardProgram.Before, toolUseId, "Bash", call),
            Hook(GuardProgram.Permission, toolUseId, "Bash", call), ToolDone(toolUseId, byHook, isError: !byHook),
        ];
    }

    private IEnumerable<string> HookAnswers() => FakeClaudeLog.Read(_world.LogPath).Where(entry => entry.HasKind("hook"))
        .Select(entry => System.Text.Json.JsonDocument.Parse(entry.GetProperty("output").GetString()!).RootElement)
        .Select(answer => answer.GetProperty("hookSpecificOutput"))
        .Select(output => output.TryGetProperty("permissionDecision", out var decision)
            ? decision.GetString()!
            : output.GetProperty("decision").GetProperty("behavior").GetString()!);

    private async Task AssertNothingLeftAsync()
    {
        Assert.Empty(await _world.QueryAsync<Guid>("SELECT id FROM sessions"));
        Assert.Empty(_world.Launches);
        Assert.Single((await TestRepo.RunAsync(_world.Repo, "worktree", "list")).Split('\n'));
        Assert.Equal("main", await TestRepo.RunAsync(_world.Repo, "branch", "--format=%(refname:short)"));
    }
}
