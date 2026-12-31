using System.Collections.Concurrent;

namespace FloorZero.Engine;

public sealed record GitIdentity(string Name, string Email);

public sealed record Worktree(string Repo, string Path, string Branch);

public sealed class WorktreeManager(
    string root, GitIdentity? identity, TimeSpan? branchLimit = null, IReadOnlyDictionary<string, string>? gitVariables = null)
{
    private const int MaxAttempts = 100;

    private static readonly string[] NoHooks = ["-c", "core.hooksPath=/dev/null"];
    private static readonly string[] ShowUntracked = ["-c", "status.showUntrackedFiles=all"];
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> RepoLocks = new();

    private readonly TimeSpan _limit = branchLimit ?? TimeSpan.FromSeconds(30);
    private readonly GitCalls _git = new(gitVariables);

    public async Task<Worktree> CreateAsync(string repo, string branch, string baseRef, CancellationToken ct)
    {
        var who = identity ?? throw new InvalidOperationException("A git identity is required to create a worktree.");
        var layout = await RepoLayout.ReadAsync(_git, repo, ct) ?? throw new InvalidOperationException($"{repo} is not a readable git repo.");
        await GitRefs.EnsureBranchNameAsync(_git, repo, branch, ct);
        var start = await GitRefs.ResolveCommitAsync(_git, repo, baseRef, ct);
        var repoFolder = RepoFolderName.For(layout);
        var gate = RepoLocks.GetOrAdd(repoFolder, _ => new SemaphoreSlim(1, 1));

        await gate.WaitAsync(ct);
        try
        {
            await WorktreeSetup.EnsureSupportedAsync(_git, repo, ct);
            return await AddAsync(repo, repoFolder, branch, start, who, ct);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<bool> SaveAllAsync(Worktree tree, string message, CancellationToken ct)
    {
        await WorktreeLocks.ClearAsync(_git, tree.Path, ct);
        (await _git.RunAsync(tree.Path, ["add", "-A"], ct)).EnsureSuccess();

        var staged = await _git.RunAsync(tree.Path, ["diff", "--cached", "--quiet"], ct);
        if (staged.ExitCode == 0)
        {
            return false;
        }

        if (staged.ExitCode != 1)
        {
            staged.EnsureSuccess();
        }

        (await _git.RunAsync(tree.Path, [.. NoHooks, "commit", "-m", message], ct)).EnsureSuccess();
        return true;
    }

    public async Task RemoveAsync(Worktree tree, CancellationToken ct)
    {
        var status = (await _git.RunAsync(tree.Path, [.. ShowUntracked, "status", "--porcelain"], ct)).EnsureSuccess();
        if (status.Output.Trim().Length > 0)
        {
            throw new InvalidOperationException($"The worktree {tree.Path} has unsaved changes.");
        }

        (await _git.RunAsync(tree.Repo, [.. ShowUntracked, "worktree", "remove", "--", tree.Path], ct)).EnsureSuccess();
    }

    private async Task<Worktree> AddAsync(string repo, string repoFolder, string branch, string baseRef, GitIdentity who, CancellationToken ct)
    {
        for (var number = 1; number <= MaxAttempts; number++)
        {
            var name = number == 1 ? branch : $"{branch}-{number}";
            var path = Path.Combine(root, repoFolder, FolderName(name));
            if (Directory.Exists(path))
            {
                continue;
            }

            var created = await CreateBranchAsync(repo, name, baseRef);
            if (created.ExitCode != 0)
            {
                if (await BranchExistsAsync(repo, name, ct))
                {
                    continue;
                }

                created.EnsureSuccess();
            }

            try
            {
                var added = await _git.RunAsync(repo, [.. NoHooks, "worktree", "add", "--", path, name], ct, contactsRemote: true);
                if (added.ExitCode != 0 && added.Error.Contains($"'{path.Replace('\\', '/')}' already exists", StringComparison.Ordinal))
                {
                    await CleanUpAsync(repo, path, name, ownsFolder: false);
                    continue;
                }

                added.EnsureSuccess();
                await WorktreeSetup.ApplyIdentityAsync(_git, path, who, ct);
                return new Worktree(repo, path, name);
            }
            catch (Exception original)
            {
                var failure = await CleanUpAsync(repo, path, name, await OwnsFolderAsync(repo, name));
                if (failure is not null)
                {
                    original.Data["cleanup"] = failure;
                }

                throw;
            }
        }

        throw new InvalidOperationException($"No free worktree folder for {branch} after {MaxAttempts} tries.");
    }

    private async Task<GitResult> CreateBranchAsync(string repo, string name, string baseRef)
    {
        using var limit = new CancellationTokenSource(_limit);
        try
        {
            return await _git.RunAsync(repo, ["branch", "--no-track", "--", name, baseRef], limit.Token);
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException($"git branch {name} took longer than {_limit.TotalSeconds} s, a hook of the repo may hang. Delete refs/heads/{name}.lock by hand if it is left.");
        }
    }

    private async Task<bool> OwnsFolderAsync(string repo, string branch)
    {
        var listed = await _git.RunAsync(repo, ["worktree", "list", "--porcelain"], CancellationToken.None);
        return listed.ExitCode == 0 && listed.Lines.Contains($"branch refs/heads/{branch}");
    }

    private async Task<string?> CleanUpAsync(string repo, string path, string branch, bool ownsFolder)
    {
        var failures = new List<string>();
        if (ownsFolder)
        {
            var remove = await _git.RunAsync(repo, ["worktree", "remove", "--force", "--force", "--", path], CancellationToken.None);
            if (remove.ExitCode != 0 && !await TryDeleteFolderAsync(path))
            {
                failures.Add($"{path} could not be deleted");
            }
        }

        var prune = await _git.RunAsync(repo, ["worktree", "prune"], CancellationToken.None);
        var delete = await _git.RunAsync(repo, ["branch", "-D", "--", branch], CancellationToken.None);
        failures.AddRange(new[] { prune, delete }.Where(result => result.ExitCode != 0).Select(result => result.Error.Trim()));
        return failures.Count == 0 ? null : $"Cleaning up {path} failed: {string.Join("; ", failures)}";
    }

    private static async Task<bool> TryDeleteFolderAsync(string path)
    {
        try
        {
            await PatientDelete.RunAsync(() => DeleteIfPresent(path), 20, TimeSpan.FromMilliseconds(250), CancellationToken.None);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void DeleteIfPresent(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private async Task<bool> BranchExistsAsync(string repo, string name, CancellationToken ct)
    {
        var result = await _git.RunAsync(repo, ["show-ref", "--verify", "--quiet", $"refs/heads/{name}"], ct);
        if (result.ExitCode == 1)
        {
            return false;
        }

        result.EnsureSuccess();
        return true;
    }

    private static string FolderName(string branch) =>
        string.Concat(branch.Select(character => character == '/' || Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0 ? '-' : character));
}
