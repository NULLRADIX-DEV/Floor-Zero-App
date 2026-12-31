namespace FloorZero.Core.Guarding.Rules;

public sealed class SpendRule : IGuardRule
{
    private static readonly string[] McpWords = ["purchase", "checkout", "buy", "payment"];
    private static readonly HashSet<string> StripeWrites = ["create", "confirm", "capture", "pay", "post"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var spends = (actions.Mcp is { } mcp && McpWords.Any(word => mcp.Full.Contains(word, StringComparison.Ordinal)))
                     || actions.Calls.Any(c => c.Name == "stripe" && c.Arguments.Any(a => StripeWrites.Contains(a.Text)))
                     || actions.Gh.Any(g => g.Api is { IsWrite: true } api && api.Segments.Contains("billing"));
        if (spends) return Decisions.Deny("spend", "Kaufen, Bezahlen und Abos sind nicht erlaubt.");
        return actions.Calls.Any(c => CloudCalls.Of(c) == CloudEffect.Costs) || actions.Gh.Any(g => g.Is("codespace", "create"))
            ? Decisions.Ask("spend", "Dieser Aufruf kann in der Cloud etwas mieten oder ändern, das Geld kostet.")
            : null;
    }
}
