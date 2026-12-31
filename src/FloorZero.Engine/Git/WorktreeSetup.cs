namespace FloorZero.Engine;

internal static class WorktreeSetup
{
    public static async Task EnsureSupportedAsync(GitCalls git, string repo, CancellationToken ct)
    {
        var bare = await git.RunAsync(repo, ["config", "--type=bool", "--get", "core.bare"], ct);
        if (bare.ExitCode > 1)
        {
            throw new InvalidOperationException($"Could not read the git config of {repo}.");
        }

        if (bare.ExitCode == 0 && bare.Output.Trim() == "true" || await RepoLayout.RedirectsWorktreeAsync(git, repo, ct))
        {
            throw new InvalidOperationException($"The repo {repo} sets core.bare or core.worktree and cannot get extra worktrees.");
        }

        (await git.RunAsync(repo, ["config", "extensions.worktreeConfig", "true"], ct)).EnsureSuccess();
    }

    public static async Task ApplyIdentityAsync(GitCalls git, string tree, GitIdentity who, CancellationToken ct)
    {
        (string Key, string Value)[] settings =
        [
            ("user.name", who.Name), ("user.email", who.Email),
            ("author.name", who.Name), ("author.email", who.Email),
            ("committer.name", who.Name), ("committer.email", who.Email),
            ("commit.gpgsign", "false"), ("tag.gpgsign", "false"),
        ];

        foreach (var (key, value) in settings)
        {
            (await git.RunAsync(tree, ["config", "--worktree", "--", key, value], ct)).EnsureSuccess();
        }
    }
}
