namespace FloorZero.Core.Guarding.Rules;

public sealed class OutsideRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        if (!ToolNames.Writes(request.Tool)) return null;
        var actions = ToolInspector.Inspect(request);
        return actions.Paths.Any(p => !WritableAreas.Contains(p.Path, scope, actions.Links))
            ? Decisions.Deny("outside", "Schreiben ist nur im Arbeitsordner erlaubt.")
            : null;
    }
}
