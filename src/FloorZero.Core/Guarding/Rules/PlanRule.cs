namespace FloorZero.Core.Guarding.Rules;

public sealed class PlanRule : IGuardRule
{
    private static readonly HashSet<string> CodeChangingGit = ["commit", "push", "apply", "am", "cherry-pick", "revert", "merge", "rebase"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        if (!scope.PlanPending) return null;
        var actions = ToolInspector.Inspect(request);
        var changesCode = ToolNames.Writes(request.Tool)
                          || actions.Git.Any(git => CodeChangingGit.Contains(git.Subcommand))
                          || actions.Paths.Any(p => p.IsWrite && !p.Dynamic && WritableAreas.InWorkAreas(p.Path, scope, actions.Links));
        return changesCode ? Decisions.Deny("plan", "Der Plan ist noch nicht freigegeben, Code darf nicht geändert werden.") : null;
    }
}
