namespace FloorZero.Core.Guarding.Rules;

public sealed class ProtectionRule : IGuardRule
{
    private static readonly string[] Changes = ["set", "delete", "remove"];
    private static readonly string[] ProtectedSegments = ["protection", "rulesets", "environments", "collaborators", "invitations", "secrets", "variables"];
    private static readonly string[] ProtectedGraphql = ["ProtectionRule", "Ruleset"];
    private static readonly string[] CheckResults = ["statuses", "check-runs", "check-suites"];
    private static readonly string[] Setting = ["create", "update", "set", "add", "post"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope) =>
        ToolInspector.Inspect(request).Gh.Any(IsProtectionChange) || SetsCheckResult(request.Tool)
            ? Decisions.Deny("protection", "Schutzregeln, Geheimnisse und Rechte von Repos ändern Agents nicht.")
            : null;

    // A commit status or a check run, set through another server
    private static bool SetsCheckResult(string tool)
    {
        if (!McpToolName.TryParse(tool, out _)) return false;
        var words = ReadingCalls.Words(tool);
        return words.Any(Setting.Contains)
               && (words.Contains("commit") && words.Contains("status")
                   || words.Contains("check") && words.Any(w => w is "run" or "runs" or "suite" or "suites"));
    }

    private static bool IsProtectionChange(GhCommand gh)
    {
        if (gh.Is("secret", Changes) || gh.Is("variable", Changes)) return true;
        if (gh.Is("repo", "edit")) return gh.Args.Options.Any(o => o.Name.StartsWith("--visibility", StringComparison.Ordinal));
        return gh.Api is { IsWrite: true } api
               && (api.Segments.Any(ProtectedSegments.Contains) || api.Segments.Any(CheckResults.Contains)
                   || api.Fields.ContainsKey("visibility") || api.Fields.ContainsKey("private")
                   || api.IsGraphql && ProtectedGraphql.Any(word => api.Query.Contains(word, StringComparison.OrdinalIgnoreCase)));
    }
}
