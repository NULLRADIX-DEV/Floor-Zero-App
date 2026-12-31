using FloorZero.Core.Guarding.Rules;

namespace FloorZero.Core.Guarding;

public static class GuardPolicy
{
    private static readonly IGuardRule[] Rules =
    [
        new OwnProgramRule(), new SpendRule(), new DeleteRule(), new BlockedRule(), new ClipsRule(), new PlanRule(), new ReadOnlyRule(),
        new MergeRule(), new UnreadPushRule(), new TrackingRefRule(), new ProtectionRule(), new GuardFilesRule(), new OutsideRule(),
        new IsolatedAgentRule(), new UnreleasedToolRule(), new PowerShellRule(),
    ];

    public static GuardDecision Decide(ToolRequest request, GuardScope scope)
    {
        try
        {
            var decision = Evaluate(request, scope);
            return decision.Verdict != Verdict.Allow && StopsByPath(decision) && ToolInspector.Inspect(request).HasStale
                ? decision with { Reason = decision.Reason + " Nach cd ohne && gilt auch der alte Ordner, schreibe cd x && befehl." }
                : decision;
        }
        catch (InvalidToolInputException e)
        {
            return Decisions.Deny("input", $"Ungültige Eingabe: {e.Message}");
        }
        catch (Exception)
        {
            return Decisions.Deny("error", "Der Wächter konnte den Aufruf nicht prüfen.");
        }
    }

    private static bool StopsByPath(GuardDecision decision) =>
        decision.Rule is "blocked" or "guard" or "outside" || decision.Rule == "delete" && decision.Reason.StartsWith("Rekursives", StringComparison.Ordinal);

    private static GuardDecision Evaluate(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var matches = Rules.Select(rule => rule.Check(request, scope)).OfType<GuardDecision>().ToList();
        var unclear = actions.Unclear.Count == 0
            ? null
            : Decisions.Deny("unclear", $"Der Befehl ist für den Wächter nicht eindeutig lesbar: {actions.Unclear[0]}.");
        return matches.FirstOrDefault(m => m.Verdict == Verdict.Deny)
               ?? unclear
               ?? matches.FirstOrDefault(m => m.Verdict == Verdict.AskCeo)
               ?? new GuardDecision(Verdict.Allow, "default", "Keine Regel greift.");
    }
}
