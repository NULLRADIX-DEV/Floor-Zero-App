using System.Diagnostics;
using FloorZero.Core.Guarding;
using FloorZero.Host.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class GuardApprovalTests : IAsyncDisposable
{
    private const string Held = "Angehalten, der CEO muss zustimmen. Arbeite an etwas anderem weiter und wiederhole danach genau diesen Aufruf.";
    private const string Refused = "Der CEO hat das abgelehnt. Such einen anderen Weg.";
    private const string Delete = "gh repo delete acme/blocked";

    private readonly GuardFixture _guard = new();

    public ValueTask DisposeAsync() => _guard.DisposeAsync();

    [Fact]
    public async Task Ask_is_denied_until_granted()
    {
        await _guard.StartAsync();

        var first = await _guard.BashAsync(Delete);
        var second = await _guard.BashAsync(Delete);
        _guard.Approvals.Grant();
        var third = await _guard.BashAsync(Delete);

        Assert.Equal(("deny", Held), (first.Decision, first.Reason));
        Assert.Equal(("deny", Held), (second.Decision, second.Reason));
        Assert.Equal("allow", third.Decision);
        Assert.Single(_guard.Approvals.Asked.Select(a => a.CallHash).Distinct());
        Assert.Equal(_guard.Session, _guard.Approvals.Asked[0].Session);
        Assert.EndsWith($"Bash: {Delete}", _guard.Approvals.Asked[0].Summary);
    }

    [Fact]
    public async Task Grant_holds_when_only_the_description_changes()
    {
        await _guard.StartAsync();
        await _guard.PostAsync("Bash", new { command = Delete, description = "Delete the repo" });
        _guard.Approvals.Grant();

        var reply = await _guard.PostAsync("Bash", new { command = Delete, description = "Remove the repository" });

        Assert.Equal("allow", reply.Decision);
    }

    [Fact]
    public async Task Granted_call_passes_once()
    {
        await _guard.StartAsync();
        await _guard.BashAsync(Delete);
        _guard.Approvals.Grant();

        Assert.Equal("allow", (await _guard.BashAsync(Delete)).Decision);
        Assert.Equal("deny", (await _guard.BashAsync(Delete)).Decision);
    }

    [Fact]
    public async Task Changed_command_needs_new_approval()
    {
        await _guard.StartAsync();
        await _guard.BashAsync(Delete);
        _guard.Approvals.Grant();

        Assert.Equal("deny", (await _guard.BashAsync(Delete + "2")).Decision);
    }

    [Fact]
    public async Task Same_words_in_other_fields_need_new_approval()
    {
        await _guard.StartAsync();
        await _guard.PostAsync("Bash", new { command = Delete, description = "tidy" });
        _guard.Approvals.Grant();

        var reply = await _guard.PostAsync("Bash", new { command = Delete, timeout = "tidy" });

        Assert.Equal("deny", reply.Decision);
    }

    [Fact]
    public async Task Refused_call_stays_denied()
    {
        await _guard.StartAsync();
        await _guard.BashAsync(Delete);
        _guard.Approvals.Refuse();

        var first = await _guard.BashAsync(Delete);
        var second = await _guard.BashAsync(Delete);

        Assert.Equal(("deny", Refused), (first.Decision, first.Reason));
        Assert.Equal(("deny", Refused), (second.Decision, second.Reason));
    }

    [Theory]
    [InlineData("ls")]
    [InlineData("claude -p hi")]
    public async Task Clear_answer_of_the_rules_asks_nobody(string command)
    {
        await _guard.StartAsync();

        await _guard.BashAsync(command);

        Assert.Empty(_guard.Approvals.Asked);
    }

    [Theory]
    [InlineData("mysql -u root --password=abc -e 'DROP DATABASE shop'")]
    [InlineData("DB_PWD=x && gh repo delete acme/blocked")]
    public async Task Held_command_with_a_password_asks_nobody(string command)
    {
        await _guard.StartAsync();

        var reply = await _guard.BashAsync(command);

        Assert.Equal(("deny", "Nimm das Geheimnis aus dem Befehl oder schreibe \"${NAME}\", sonst sieht der CEO nicht, was er freigibt."), (reply.Decision, reply.Reason));
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Theory]
    [InlineData("command", "mysql --password=abc -e 'DROP DATABASE shop'")]
    [InlineData("cmd", "DB_PWD=x && gh repo delete acme/blocked")]
    public async Task Held_call_of_another_tool_with_a_password_asks_nobody(string field, string command)
    {
        await _guard.StartAsync();

        var reply = await _guard.PostAsync("mcp__acme__run", new Dictionary<string, string> { [field] = command });

        Assert.Equal(("deny", "Nimm das Geheimnis aus dem Befehl oder schreibe \"${NAME}\", sonst sieht der CEO nicht, was er freigibt."), (reply.Decision, reply.Reason));
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Fact]
    public async Task Grant_that_arrives_just_after_the_limit_counts()
    {
        await _guard.StartAsync(approvals: new LateApprovals(), approvalLimit: TimeSpan.FromMilliseconds(200));

        Assert.Equal("allow", (await _guard.BashAsync(Delete)).Decision);
    }

    [Fact]
    public async Task Push_check_shares_the_limit_of_the_rules()
    {
        using var folder = new TempFolder();
        var repo = await TestRepo.CreateAsync(folder.Path);
        await TestRemote.AddAsync(repo, folder.Path);
        await TestRepo.CommitFileAsync(repo, "big.txt", string.Concat(Enumerable.Repeat(new string('x', 1023) + "\n", 10 * 1024)), "add big file");
        var limit = TimeSpan.FromSeconds(3);
        var clock = new Stopwatch();
        var decider = new GuardDecider(new FakeApprovals(), RepoChecks.Allow, (_, _) =>
        {
            Thread.Sleep(limit - clock.Elapsed - TimeSpan.FromMilliseconds(60));
            return new GuardDecision(Verdict.Allow, "default", "frei");
        }, limit);
        var request = _guard.World.Request("Bash", "git push origin main") with { WorkingDirectory = repo };

        clock.Start();
        await Assert.ThrowsAsync<TimeoutException>(() =>
            decider.DecideAsync(Guid.Empty, request, _guard.World.Scope(), HookStage.PermissionRequest, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Summary_names_the_reason_of_the_rule()
    {
        await _guard.StartAsync();

        await _guard.BashAsync(Delete);

        Assert.StartsWith("Ein GitHub-Repo wird gelöscht.\n", Assert.Single(_guard.Approvals.Asked).Summary);
    }

    [Fact]
    public async Task Late_approval_is_cancelled()
    {
        var approvals = new WaitingApprovals();
        await _guard.StartAsync(approvals: approvals);

        var clock = Stopwatch.StartNew();
        var reply = await _guard.BashAsync(Delete);

        Assert.Equal("deny", reply.Decision);
        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8));
        await WaitForAsync(() => approvals.Cancelled);
    }

    [Fact]
    public async Task Approval_that_blocks_is_given_up()
    {
        using var release = new ManualResetEventSlim();
        await _guard.StartAsync(approvals: new BlockingApprovals(release), approvalLimit: TimeSpan.FromMilliseconds(200));

        var reply = await _guard.BashAsync(Delete);
        release.Set();

        Assert.Equal("deny", reply.Decision);
    }

    [Fact]
    public async Task Approval_is_not_asked_when_time_is_up()
    {
        using var release = new ManualResetEventSlim();
        var approvals = new FakeApprovals();
        var decider = new GuardDecider(approvals, RepoChecks.Allow, (_, _) =>
        {
            release.Wait(TimeSpan.FromSeconds(30));
            return new GuardDecision(Verdict.AskCeo, "delete", "x");
        }, TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAsync<TimeoutException>(() => DecideAsync(decider));
        release.Set();
        await Task.Delay(200, TestContext.Current.CancellationToken);

        Assert.Empty(approvals.Asked);
    }

    [Fact]
    public async Task Check_is_given_up_after_ten_seconds()
    {
        using var release = new ManualResetEventSlim();
        var decider = new GuardDecider(new FakeApprovals(), RepoChecks.Allow, (_, _) => Block(release));
        var clock = Stopwatch.StartNew();

        await Assert.ThrowsAsync<TimeoutException>(() => DecideAsync(decider));
        release.Set();

        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(13));
    }

    [Fact]
    public async Task Failing_approvals_deny()
    {
        await _guard.StartAsync(approvals: new BrokenApprovals());

        var reply = await _guard.BashAsync(Delete);

        Assert.Equal("deny", reply.Decision);
        Assert.Single(_guard.Problems);
    }

    [Fact]
    public async Task Slow_rule_is_denied()
    {
        using var release = new ManualResetEventSlim();
        await _guard.StartAsync((_, _) => Block(release), limit: TimeSpan.FromMilliseconds(200));

        var reply = await _guard.BashAsync("ls");
        release.Set();

        Assert.Equal("deny", reply.Decision);
        Assert.Contains(nameof(TimeoutException), Assert.Single(_guard.Problems).Text);
        Assert.Contains("Zeitlimit", reply.Reason);
    }

    [Fact]
    public async Task At_most_four_decisions_run_at_once()
    {
        using var release = new ManualResetEventSlim();
        var started = 0;
        var decider = Decider((_, _) =>
        {
            Interlocked.Increment(ref started);
            return Block(release);
        });

        var calls = Enumerable.Range(0, 10).Select(_ => DecideAsync(decider)).ToList();
        await WaitForAsync(() => Volatile.Read(ref started) == 4);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        var atOnce = Volatile.Read(ref started);
        release.Set();
        var decisions = await Task.WhenAll(calls);

        Assert.Equal(4, atOnce);
        Assert.All(decisions, decision => Assert.Equal(Verdict.Allow, decision.Verdict));
    }

    [Fact]
    public async Task Full_queue_is_denied()
    {
        using var release = new ManualResetEventSlim();
        var decider = Decider((_, _) => Block(release));

        var calls = Enumerable.Range(0, 36).Select(_ => DecideAsync(decider)).ToList();
        await Assert.ThrowsAsync<InvalidOperationException>(() => DecideAsync(decider));
        release.Set();

        Assert.All(await Task.WhenAll(calls), decision => Assert.Equal(Verdict.Allow, decision.Verdict));
    }

    [Fact]
    public async Task Slow_work_keeps_its_place_until_it_ends()
    {
        using var release = new ManualResetEventSlim();
        var started = 0;
        var decider = Decider((_, _) =>
        {
            Interlocked.Increment(ref started);
            return Block(release);
        }, TimeSpan.FromMilliseconds(300));

        var slow = Enumerable.Range(0, 4).Select(_ => DecideAsync(decider)).ToList();
        foreach (var call in slow) await Assert.ThrowsAsync<TimeoutException>(() => call);
        await WaitForAsync(() => Volatile.Read(ref started) == 4);
        await Assert.ThrowsAsync<TimeoutException>(() => DecideAsync(decider));
        var startedWhileBlocked = Volatile.Read(ref started);
        release.Set();

        Assert.Equal(4, startedWhileBlocked);
        Assert.Equal(Verdict.Allow, (await DecideAsync(decider)).Verdict);
    }

    private static GuardDecision Block(ManualResetEventSlim release)
    {
        release.Wait(TimeSpan.FromSeconds(30));
        return new GuardDecision(Verdict.Allow, "default", "frei");
    }

    private static GuardDecider Decider(Func<ToolRequest, GuardScope, GuardDecision> rules, TimeSpan? limit = null) =>
        new(new FakeApprovals(), RepoChecks.Allow, rules, limit ?? TimeSpan.FromSeconds(30));

    private Task<GuardDecision> DecideAsync(GuardDecider decider) =>
        decider.DecideAsync(Guid.Empty, _guard.World.Request("Bash", "ls"), _guard.World.Scope(), HookStage.PermissionRequest, TestContext.Current.CancellationToken);

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (!condition()) await Task.Delay(10, timeout.Token);
    }

    private sealed class WaitingApprovals : IApprovals
    {
        private volatile bool _cancelled;

        public bool Cancelled => _cancelled;

        public async Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
            catch (OperationCanceledException)
            {
                _cancelled = true;
                throw;
            }

            return ApprovalAnswer.Granted;
        }
    }

    // Its commit is under way when the token is cancelled
    private sealed class LateApprovals : IApprovals
    {
        public async Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct)
        {
            var cancelled = new TaskCompletionSource();
            using var registration = ct.Register(cancelled.SetResult);
            await cancelled.Task;
            await Task.Delay(300, CancellationToken.None);
            return ApprovalAnswer.Granted;
        }
    }

    private sealed class BlockingApprovals(ManualResetEventSlim release) : IApprovals
    {
        public Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct)
        {
            release.Wait(TimeSpan.FromSeconds(30), CancellationToken.None);
            return Task.FromResult(ApprovalAnswer.Granted);
        }
    }

    private sealed class BrokenApprovals : IApprovals
    {
        public Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct) =>
            throw new InvalidOperationException("database down");
    }
}
