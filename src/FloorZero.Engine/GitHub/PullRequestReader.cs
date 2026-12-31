using System.Text.Json;
using FloorZero.Core;
using FloorZero.Core.GitHub;

namespace FloorZero.Engine.GitHub;

public sealed record PullRequestReading(PullRequest Pull, bool ReviewRequired, IReadOnlyList<string> GreenChecks, IReadOnlyList<string> ActionChecks);

public static class PullRequestReader
{
    // Every other state means GitHub is not done or knows of a check that is not green
    private static readonly string[] SettledStates = ["CLEAN", "HAS_HOOKS", "BLOCKED", "BEHIND", "DIRTY", "DRAFT"];
    private static readonly string[] SettledMergeable = ["MERGEABLE", "CONFLICTING"];

    public static PullRequestReading Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var number = root.IntProperty("number") ?? throw new JsonException("number is missing");
        var state = Required(root, "state");
        var mergeable = Required(root, "mergeable");
        var mergeState = Required(root, "mergeStateStatus");
        if (!root.TryGetProperty("statusCheckRollup", out var rollup) || rollup.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("statusCheckRollup is missing");
        }

        var checks = rollup.EnumerateArray().Select(Check).ToList();
        var blocked = state == "OPEN" && mergeState == "BLOCKED";

        var pull = new PullRequest(
            number,
            Open: state == "OPEN",
            Merged: state == "MERGED",
            Draft: root.BoolProperty("isDraft") ?? throw new JsonException("isDraft is missing"),
            Head: Required(root, "headRefOid"),
            HeadBranch: Required(root, "headRefName"),
            FromFork: root.BoolProperty("isCrossRepository") ?? true,
            BaseBranch: Required(root, "baseRefName"),
            Overall(checks, settled: SettledMergeable.Contains(mergeable) && SettledStates.Contains(mergeState)),
            RedChecks: [.. checks.Where(check => check.State == CheckState.Red).Select(check => check.Name)],
            Conflicts: mergeable == "CONFLICTING" || mergeState == "DIRTY",
            Behind: mergeState == "BEHIND",
            AwaitsApproval: false,
            blocked ? MergeBlock.Other : MergeBlock.None);

        var notGreen = checks.Where(check => check.State != CheckState.Green).Select(check => check.Name);
        IReadOnlyList<string> green = [.. checks.Select(check => check.Name).Except(notGreen)];
        return new PullRequestReading(
            pull,
            blocked && root.StringProperty("reviewDecision") == "REVIEW_REQUIRED",
            green,
            [.. rollup.EnumerateArray().Where(IsActionsRun).Select(entry => Check(entry).Name).Intersect(green)]);
    }

    // Methods the repo allows, the preferred one first
    public static IReadOnlyList<string> MergeMethods(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        (string Method, string Field)[] methods = [("merge", "mergeCommitAllowed"), ("squash", "squashMergeAllowed"), ("rebase", "rebaseMergeAllowed")];
        return [.. methods.Where(method => root.BoolProperty(method.Field) == true).Select(method => method.Method)];
    }

    public static int? BehindBy(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.IntProperty("behind_by") ?? throw new JsonException("behind_by is missing");
    }

    private static string Required(JsonElement element, string name) =>
        element.StringProperty(name) ?? throw new JsonException($"{name} is missing");

    private static bool IsActionsRun(JsonElement entry) =>
        entry.StringProperty("__typename") == "CheckRun" && !string.IsNullOrEmpty(entry.StringProperty("workflowName"));

    private static (string Name, CheckState State) Check(JsonElement entry) => entry.StringProperty("__typename") switch
    {
        "CheckRun" => (entry.StringProperty("name") ?? "", RunState(entry)),
        "StatusContext" => (entry.StringProperty("context") ?? "", ContextState(entry)),
        _ => ("", CheckState.Pending),
    };

    private static CheckState RunState(JsonElement run) => run.StringProperty("status") != "COMPLETED"
        ? CheckState.Pending
        : run.StringProperty("conclusion") switch
        {
            "SUCCESS" or "SKIPPED" or "NEUTRAL" => CheckState.Green,
            "FAILURE" or "CANCELLED" or "TIMED_OUT" or "ACTION_REQUIRED" or "STARTUP_FAILURE" or "STALE" => CheckState.Red,
            _ => CheckState.Pending,
        };

    private static CheckState ContextState(JsonElement context) => context.StringProperty("state") switch
    {
        "SUCCESS" => CheckState.Green,
        "FAILURE" or "ERROR" => CheckState.Red,
        _ => CheckState.Pending,
    };

    private static CheckState Overall(IReadOnlyList<(string Name, CheckState State)> checks, bool settled)
    {
        if (checks.Any(check => check.State == CheckState.Red)) return CheckState.Red;
        if (!settled || checks.Any(check => check.State == CheckState.Pending)) return CheckState.Pending;
        return checks.Count == 0 ? CheckState.None : CheckState.Green;
    }
}
