namespace FloorZero.Core.Guarding.Rules;

// Roles that only read: what is not known to read is denied
public sealed class ReadOnlyRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        if (!scope.ReadOnly) return null;
        var actions = ToolInspector.Inspect(request);
        if (actions.Calls.Any(ElsewhereCalls.Reaches) || ElsewhereCalls.Named(actions))
            return Decisions.Deny("readonly", "In dieser Rolle änderst du nichts auf anderen Rechnern oder Diensten. Brauchst du das, frag mit blocked.");

        var changes = actions.Paths.Any(p => p.IsWrite && !IsScratch(p, scope, actions.Links))
                      || !actions.Git.All(ReadingCalls.Reads)
                      || !actions.Gh.All(ReadingCalls.Reads)
                      || McpToolName.TryParse(request.Tool, out _) && !ReadingCalls.Reads(request.Tool);
        return changes
            ? Decisions.Deny("readonly", "In dieser Rolle änderst du nichts am Code. Melde den Befund mit report oder gib die Arbeit weiter.")
            : null;
    }

    // The temp folder, as far as it is no part of the work
    private static bool IsScratch(TouchedPath path, GuardScope scope, LinkCache links) =>
        !path.Dynamic && WritableAreas.InTemp(path.Path, links) && !WritableAreas.InWorkAreas(path.Path, scope, links);
}
