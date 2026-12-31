namespace FloorZero.Core.Guarding.Rules;

public sealed class GuardFilesRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var folders = scope.ProtectedPaths.Where(path => !string.IsNullOrWhiteSpace(path)).ToList();
        var touches = actions.Paths.Any(p => (p.IsWrite || p.Access is PathAccess.Unknown or PathAccess.Value)
                                             && folders.Any(f => p.Reaches(f, actions.Links) && !IsOwnWork(p, f, scope, actions.Links)
                                                                      && !OnlyNamesWorkAround(p, f, scope, actions.Links)))
                      || (actions.Unclear.Count > 0 || actions.Indirect) && SafetyNet.HitsFolder(actions.Texts, folders, scope.WorkFolder);
        return touches || actions.ClaudeWeakened
            ? Decisions.Deny("guard", "Dateien und Einrichtung des Wächters sowie Berechtigungen von Claude ändern Agents nicht.")
            : null;
    }

    // The worktree lies below a protected folder and stays free itself
    private static bool IsOwnWork(TouchedPath path, string folder, GuardScope scope, LinkCache links) =>
        GuardPath.IsInside(scope.WorkFolder, folder, links, includeFolderItself: false)
        && GuardPath.IsInside(path.Path, scope.WorkFolder, links);

    // A word like "." in the worktree does not mean the protected folder below it
    private static bool OnlyNamesWorkAround(TouchedPath path, string folder, GuardScope scope, LinkCache links) =>
        path.Access == PathAccess.Unknown
        && GuardPath.IsInside(path.Path, scope.WorkFolder, links)
        && !GuardPath.IsInside(path.Path, folder, links);
}
