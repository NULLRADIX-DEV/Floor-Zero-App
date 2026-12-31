namespace FloorZero.Engine;

internal sealed record RepoLayout(string Top, string GitCommonDir)
{
    public static async Task<RepoLayout?> ReadAsync(GitCalls git, string folder, CancellationToken ct)
    {
        var result = await git.RunAsync(folder, ["rev-parse", "--path-format=absolute", "--git-common-dir", "--show-toplevel"], ct);
        return result.ExitCode == 0 && result.Lines.Count == 2 ? new RepoLayout(result.Lines[1], result.Lines[0]) : null;
    }

    public static async Task<bool> RedirectsWorktreeAsync(GitCalls git, string folder, CancellationToken ct) =>
        (await git.RunAsync(folder, ["config", "--get", "core.worktree"], ct)).ExitCode != 1;
}
