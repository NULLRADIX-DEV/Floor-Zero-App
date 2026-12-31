namespace FloorZero.Core.Guarding.Rules;

public sealed class MergeRule : IGuardRule
{
    private static readonly string[] MergeMutations = ["mergePullRequest", "enablePullRequestAutoMerge"];
    private static readonly string[] MergeTools = ["merge_pull_request", "merge-pull-request", "mergepullrequest"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var reviewed = string.IsNullOrWhiteSpace(scope.ReviewedCommit) ? null : scope.ReviewedCommit;
        if (actions.Mcp is { } mcp && MergeTools.Any(t => mcp.Tool.Contains(t, StringComparison.Ordinal)))
            return Deny("Merge über MCP ist nicht erlaubt, benutze gh pr merge <nr> --match-head-commit <sha>");
        foreach (var gh in actions.Gh)
        {
            if (IsUnboundMerge(gh, reviewed)) return Deny("gh pr merge <nr> --match-head-commit <sha> mit genau dem geprüften Stand");
        }

        return actions.Git.Any(g => g.Push is { } push && PushesUnreviewed(push, reviewed))
            ? Deny("git push <remote> <sha>:main mit genau dem geprüften Stand")
            : null;
    }

    private static GuardDecision Deny(string hint) =>
        Decisions.Deny("merge", $"Merge und Deploy brauchen zuerst die Prüfung für genau diesen Stand. Schreibe: {hint}.");

    private static bool PushesUnreviewed(GitPush push, string? reviewed) =>
        push.ToProtected.Any(r => !(push.Force || r.Forced || r.Delete) && (reviewed is null || !string.Equals(r.Source, reviewed, StringComparison.OrdinalIgnoreCase)));

    private static bool IsUnboundMerge(GhCommand gh, string? reviewed)
    {
        if (gh.Is("pr", "merge"))
            return reviewed is null || !string.Equals(gh.Args.ValueOf("--match-head-commit")?.Text, reviewed, StringComparison.OrdinalIgnoreCase);
        if (gh.Is("workflow", "run")) return reviewed is null;
        if (gh.Api is not { IsWrite: true } api) return false;
        return api.Segments is [.., "merge" or "merges"] || api.Segments.Contains("dispatches")
               || api.IsGraphql && MergeMutations.Any(m => api.Query.Contains(m, StringComparison.OrdinalIgnoreCase))
               || api.Segments.Contains("contents") && (!api.Fields.TryGetValue("branch", out var branch) || GitPush.IsProtected(branch));
    }
}
