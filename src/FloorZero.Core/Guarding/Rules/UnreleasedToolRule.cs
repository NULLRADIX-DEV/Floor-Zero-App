namespace FloorZero.Core.Guarding.Rules;

public sealed class UnreleasedToolRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope) =>
        ToolNames.IsReleased(request.Tool)
            ? null
            : Decisions.Deny("tool", $"Das Werkzeug „{request.Tool}“ ist nicht freigegeben. {Hint(request.Tool)}");

    private static string Hint(string tool) =>
        tool == "Skill" ? "Skills sind noch nicht freigegeben, arbeite ohne sie." : "Arbeite mit den freigegebenen Werkzeugen.";
}
