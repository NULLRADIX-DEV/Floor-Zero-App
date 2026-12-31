using FloorZero.Core;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Engine;
using FloorZero.Engine.Claude;
using FloorZero.Host.Commands;
using FloorZero.Host.Guarding;

namespace FloorZero.Host.Sessions;

// Everything one session needs: allowed worktree, guard and the arguments of claude
public sealed class SessionScope
{
    private readonly HostContext _host;
    private readonly GuardEndpoint _endpoint;
    private readonly Worktree _worktree;

    private SessionScope(
        HostContext host, Guid id, Worktree worktree, GuardSessions guard, GuardEndpoint endpoint, ClaudeLaunch launch, HookAlarm hooks)
    {
        (_host, Id, _worktree, Guard, _endpoint, Launch, Hooks) = (host, id, worktree, guard, endpoint, launch, hooks);
    }

    public Guid Id { get; }

    public string WorkFolder => _worktree.Path;

    public GuardSessions Guard { get; }

    public ClaudeLaunch Launch { get; }

    public CancellationToken GuardLost => _endpoint.Stopped;

    public HookAlarm Hooks { get; }

    // A new worktree and the rows of the session, nothing stays behind when one part refuses
    public static async Task<SessionScope> CreateAsync(
        HostContext host, SessionStore sessions, Guid id, string repo, string order, ModelOptions options, CancellationToken ct)
    {
        if (!Directory.Exists(repo))
        {
            throw new HostException($"Den Ordner {repo} gibt es nicht.");
        }

        await EnsureAllowedAsync(host, repo, ct);
        var head = await Git.RunAsync(repo, ["symbolic-ref", "--quiet", "HEAD"], ct);
        if (head.ExitCode != 0)
        {
            throw new HostException("Das Repo steht auf keinem Branch.");
        }

        // The row comes first, a kill leaves nothing that nobody knows
        if (!await sessions.CreateAsync(
            id, host.Settings.DeviceName, options.Model ?? ModelOptions.DefaultModel, options.MaxBudgetUsd, [order], ct))
        {
            throw new HostException("Die Firma fehlt in der Datenbank. Bitte einmal `floorzero setup` ausführen.");
        }

        var worktrees = Worktrees(host);
        Worktree? worktree = null;
        SessionScope? scope = null;
        try
        {
            // The full ref, a tag of the same name would win otherwise
            worktree = await CreateWorktreeAsync(worktrees, repo, $"floorzero/{id.ToString("N")[^8..]}", head.Output.Trim(), ct);
            await sessions.SetWorkFolderAsync(id, worktree.Path, ct);
            scope = await OpenAsync(host, id, worktree, options, resumeFrom: null, ct);
            return scope;
        }
        catch
        {
            if (scope is not null)
            {
                await scope.CloseGuardAsync();
            }

            if (worktree is not null)
            {
                await DiscardAsync(host, worktrees, worktree);
            }

            await sessions.DeleteAsync(id, CancellationToken.None);
            throw;
        }
    }

    // The worktree of an earlier run, checked again
    public static Task<SessionScope> ReopenAsync(
        HostContext host, Guid id, string workFolder, ModelOptions options, string? resumeFrom, CancellationToken ct) =>
        OpenAsync(host, id, new Worktree(workFolder, workFolder, ""), options, resumeFrom, ct);

    public Task SaveWorkAsync(CancellationToken ct) => SaveAsync(_host, Id, _worktree.Path, ct);

    // Also for a session whose run is long over
    public static Task SaveAsync(HostContext host, Guid id, string workFolder, CancellationToken ct) =>
        Worktrees(host).SaveAllAsync(new Worktree(workFolder, workFolder, ""), $"save work of session {id.ToString("N")[^8..]}", ct);

    public async Task CloseGuardAsync()
    {
        Guard.Remove(Id);
        await _endpoint.DisposeAsync();
    }

    private static WorktreeManager Worktrees(HostContext host) => new(FloorZeroPaths.Worktrees, host.Settings.Committer);

    private static async Task<SessionScope> OpenAsync(
        HostContext host, Guid id, Worktree worktree, ModelOptions options, string? resumeFrom, CancellationToken ct)
    {
        // The branch may bring other remotes and hooks than the folder it came from
        await EnsureAllowedAsync(host, worktree.Path, ct);
        var foreign = new ForeignHooks(worktree.Path);
        if (await foreign.FindSettledAsync(ct) is { } hook)
        {
            throw new HostException(hook.Text);
        }

        var guard = new GuardSessions();
        var approvals = new ApprovalStore(host.Database, host.Settings.CompanyId);
        var hooks = new HookAlarm(foreign);
        var decider = new GuardDecider(
            approvals,
            (folder, token) => CheckAsync(host, folder, token),
            (request, scope) => hooks.Check() is { } found ? Decisions.Deny("hooks", found) : GuardPolicy.Decide(request, scope),
            powerShell: new PowerShellReader(host.ReaderProgram));
        var endpoint = await host.StartEndpoint(guard, decider, ct);
        try
        {
            endpoint.Problem += (_, text) => host.Error.WriteLine($"Wächter: {text}");
            var token = guard.Register(id, GuardScopes.For(worktree.Path, host.GuardProgram, host.Settings));
            var launch = new ClaudeLaunch(host.ClaudeProgram, worktree.Path, options.Model ?? ModelOptions.DefaultModel, host.GuardProgram)
            {
                MaxBudgetUsd = options.MaxBudgetUsd,
                ResumeFrom = resumeFrom,
                Environment = new Dictionary<string, string>
                {
                    ["FLOORZERO_GUARD_URL"] = endpoint.Url,
                    ["FLOORZERO_GUARD_TOKEN"] = token,
                },
            };
            return new SessionScope(host, id, worktree, guard, endpoint, launch, hooks);
        }
        catch
        {
            await endpoint.DisposeAsync();
            throw;
        }
    }

    private static async Task EnsureAllowedAsync(HostContext host, string folder, CancellationToken ct)
    {
        var verdict = await CheckAsync(host, folder, ct);
        if (!verdict.Allowed)
        {
            throw new HostException(verdict.Reason);
        }
    }

    // Also the guard asks this, a run may add remotes
    private static Task<RepoVerdict> CheckAsync(HostContext host, string folder, CancellationToken ct)
    {
        var settings = host.Settings;
        return RepoPolicy.CheckAsync(folder, settings.AllowedOwners, settings.Released, settings.Blocked, ct);
    }

    private static async Task<Worktree> CreateWorktreeAsync(
        WorktreeManager worktrees, string repo, string branch, string baseRef, CancellationToken ct)
    {
        try
        {
            return await worktrees.CreateAsync(repo, branch, baseRef, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new HostException(
                "Der Arbeitsordner ließ sich nicht anlegen. Bitte im Repo mit `git worktree list` und auf freien Platz prüfen.");
        }
    }

    private static async Task DiscardAsync(HostContext host, WorktreeManager worktrees, Worktree worktree)
    {
        try
        {
            await worktrees.RemoveAsync(worktree, CancellationToken.None);
            (await Git.RunAsync(worktree.Repo, ["branch", "-d", "--", worktree.Branch], CancellationToken.None)).EnsureSuccess();
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            host.Error.WriteLine($"Der Arbeitsordner {worktree.Path} ließ sich nicht wieder entfernen.");
        }
    }
}
