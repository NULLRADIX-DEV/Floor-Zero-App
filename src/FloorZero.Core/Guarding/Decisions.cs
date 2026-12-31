namespace FloorZero.Core.Guarding;

public static class Decisions
{
    public static GuardDecision Deny(string rule, string reason) => new(Verdict.Deny, rule, reason);

    public static GuardDecision Ask(string rule, string reason) => new(Verdict.AskCeo, rule, reason);
}
