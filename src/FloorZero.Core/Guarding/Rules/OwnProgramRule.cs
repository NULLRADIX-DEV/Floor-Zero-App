namespace FloorZero.Core.Guarding.Rules;

// Programs no agent starts. Answers first, such a call is named as such whatever paths it carries
public sealed class OwnProgramRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        if (OwnProgram.IsStarted(actions)) return Decisions.Deny("guard", "Das Programm floorzero gehört dem CEO. Frag ihn mit ask_ceo.");
        return SecondClaude.IsStarted(actions)
            ? Decisions.Deny("guard", "Ein zweites Claude startet nur Floor Zero. Gib Arbeit über deinen Auftrag weiter.")
            : null;
    }
}
