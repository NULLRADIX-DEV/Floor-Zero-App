namespace FloorZero.Host.Sessions;

// Read from the files of git, no process has to start
public static class MainCheckout
{
    private const string Pointer = "gitdir:";

    // Null when the folder is no linked worktree
    public static string? Of(string worktree)
    {
        var dotGit = Path.Combine(worktree, ".git");
        if (!File.Exists(dotGit))
        {
            return null;
        }

        var text = File.ReadAllText(dotGit).Trim();
        if (!text.StartsWith(Pointer, StringComparison.Ordinal))
        {
            return null;
        }

        var gitDirectory = Path.GetFullPath(text[Pointer.Length..].Trim(), worktree);
        var common = Path.Combine(gitDirectory, "commondir");
        if (!File.Exists(common))
        {
            return null;
        }

        var shared = Path.GetFullPath(File.ReadAllText(common).Trim(), gitDirectory);
        return Path.GetFileName(shared) == ".git" ? Path.GetDirectoryName(shared) : null;
    }
}
