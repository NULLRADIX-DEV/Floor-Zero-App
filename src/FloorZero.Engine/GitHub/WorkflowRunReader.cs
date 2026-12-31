using System.Text.Json;
using FloorZero.Core;
using FloorZero.Core.GitHub;

namespace FloorZero.Engine.GitHub;

public sealed record WorkflowRuns(CheckState State, IReadOnlyList<string> Red, bool AwaitsApproval);

// Jobs appear late, only the runs tell whether all of them are there
public static class WorkflowRunReader
{
    public static WorkflowRuns Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var total = root.IntProperty("total_count") ?? throw new JsonException("total_count is missing");
        var entries = root.ArrayProperty("workflow_runs").ToList();
        var runs = entries.Select(run => (Name: run.StringProperty("name") ?? "", State: State(run))).ToList();
        var awaitsApproval = entries.Any(run => run.StringProperty("conclusion") == "action_required");

        var red = runs.Where(run => run.State == CheckState.Red).Select(run => run.Name).ToList();
        if (red.Count > 0) return new WorkflowRuns(CheckState.Red, red, awaitsApproval);

        var pending = total > runs.Count || runs.Any(run => run.State == CheckState.Pending);
        return new WorkflowRuns(pending ? CheckState.Pending : CheckState.Green, [], awaitsApproval);
    }

    private static CheckState State(JsonElement run) => run.StringProperty("status") != "completed"
        ? CheckState.Pending
        : run.StringProperty("conclusion") switch
        {
            "success" or "skipped" or "neutral" => CheckState.Green,
            "failure" or "startup_failure" or "timed_out" or "cancelled" or "stale" => CheckState.Red,
            _ => CheckState.Pending,
        };
}
