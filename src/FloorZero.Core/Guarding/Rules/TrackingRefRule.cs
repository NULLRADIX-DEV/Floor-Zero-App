namespace FloorZero.Core.Guarding.Rules;

// Tracking refs say what a remote already has
public sealed class TrackingRefRule : IGuardRule
{
    // Options of fetch and pull that never take the next word as their value
    private static readonly string[] PlainOptions = ["-f", "--force", "-p", "--prune", "-t", "--tags", "--no-tags", "-q", "--quiet", "-v", "--verbose", "--progress"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var commands = actions.Git.Where(git => !git.Call.Remote).ToList();
        if (commands.Any(WritesTrackingRef) || actions.Paths.Any(path => path.IsWrite && IsTrackingFile(path.Path)))
            return Decisions.Deny("tracking", "Die gemerkten Stände der Remotes (refs/remotes) setzt nur Git selbst, lass das Ziel weg.");
        return commands.Any(MovesRemote)
            ? Decisions.Ask("tracking", "Das Ziel eines Remotes wird geändert.")
            : null;
    }

    private static bool WritesTrackingRef(GitCommand git) => git.Subcommand switch
    {
        "update-ref" => git.Args.Has("--stdin") || git.Call.Arguments.Any(word => word.Dynamic || NamesRemotes(word)),
        "symbolic-ref" => (git.Args.Positionals.Count > 1 || git.Args.Has("-d", "--delete")) && git.Call.Arguments.Any(word => word.Dynamic || NamesRemotes(word)),
        "fetch" or "pull" => git.Call.Arguments.Any(word => word.Dynamic && word.Text.Contains(':') || NamesRemotes(word) && !IsOwnTarget(git, word)),
        _ => false,
    };

    // What the named remote itself sends is on that remote
    private static bool IsOwnTarget(GitCommand git, ShellWord word)
    {
        if (!git.Args.Options.All(o => o.Value is not null || PlainOptions.Contains(o.Name))) return false;
        var positionals = git.Args.Positionals;
        if (positionals.Count < 2 || word == positionals[0] || !positionals.Contains(word) || !IsRemoteName(git, positionals[0])) return false;
        var colon = word.Text.IndexOf(':');
        return colon >= 0 && word.Text[(colon + 1)..].StartsWith($"refs/remotes/{positionals[0].Text}/", StringComparison.Ordinal);
    }

    // git reads a folder or bundle of that name when no remote has it
    private static bool IsRemoteName(GitCommand git, ShellWord word) =>
        !word.Dynamic && word.Text.IndexOfAny(['.', '/', '\\', ':']) < 0
        && git.Folder is { } folder && !Path.Exists(Path.Combine(folder, word.Text));

    private static bool IsTrackingFile(string path)
    {
        var unified = path.Replace('\\', '/');
        return unified.Contains("/.git/refs/remotes", StringComparison.OrdinalIgnoreCase)
               || unified.EndsWith("/.git/packed-refs", StringComparison.OrdinalIgnoreCase);
    }

    private static bool MovesRemote(GitCommand git) =>
        git.Subcommand == "remote" && git.Args.Positionals.FirstOrDefault()?.Text is "set-url" or "rename";

    // Git completes "remotes/x" to "refs/remotes/x", and Windows ignores the case
    private static bool NamesRemotes(ShellWord word) => word.Text.Contains("remotes/", StringComparison.OrdinalIgnoreCase);
}
