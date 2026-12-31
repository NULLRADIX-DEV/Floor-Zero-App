namespace FloorZero.Engine;

internal static class GitRefs
{
    public static async Task EnsureBranchNameAsync(GitCalls git, string repo, string name, CancellationToken ct)
    {
        var usable = name.Length > 0
            && !name.Split('/').Any(part => part.StartsWith('-'))
            && (await git.RunAsync(repo, ["check-ref-format", $"refs/heads/{name}"], ct)).ExitCode == 0;
        if (!usable)
        {
            throw new ArgumentException($"'{name}' is not a usable branch name.", nameof(name));
        }
    }

    public static async Task<string> ResolveCommitAsync(GitCalls git, string repo, string reference, CancellationToken ct)
    {
        if (reference.Length == 0 || reference.StartsWith('-'))
        {
            throw new ArgumentException($"'{reference}' is not a usable base ref.", nameof(reference));
        }

        var resolved = await git.RunAsync(repo, ["rev-parse", "--verify", "--end-of-options", $"{reference}^{{commit}}"], ct);
        return resolved.ExitCode == 0
            ? resolved.Output.Trim()
            : throw new ArgumentException($"'{reference}' is not a commit in {repo}.", nameof(reference));
    }
}
