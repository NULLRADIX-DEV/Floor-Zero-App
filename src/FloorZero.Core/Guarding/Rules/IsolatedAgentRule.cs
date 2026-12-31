using System.Text.Json;

namespace FloorZero.Core.Guarding.Rules;

public sealed class IsolatedAgentRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope) =>
        ToolNames.StartsAgent(request.Tool)
        && request.Input.TryGetProperty("isolation", out var isolation)
        && isolation.ValueKind != JsonValueKind.Null
            ? Decisions.Deny("tool", "Ein abgetrennter Agent ist nicht freigegeben. Starte den Agenten ohne isolation.")
            : null;
}
