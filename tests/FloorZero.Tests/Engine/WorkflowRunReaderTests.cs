using FloorZero.Core.GitHub;
using FloorZero.Engine.GitHub;
using static FloorZero.Tests.Support.GhAnswers;

namespace FloorZero.Tests.Engine;

public sealed class WorkflowRunReaderTests
{
    [Fact]
    public void Finished_runs_are_green()
    {
        Assert.Equal(CheckState.Green, WorkflowRunReader.Read(Runs()).State);
        Assert.Equal(CheckState.Green,
            WorkflowRunReader.Read(Runs(Workflow("ci"), Workflow("docs", "skipped"), Workflow("size", "neutral"))).State);
    }

    [Theory]
    [InlineData("in_progress")]
    [InlineData("queued")]
    [InlineData("waiting")]
    [InlineData("something_new")]
    public void Run_that_is_not_completed_is_pending(string status) =>
        Assert.Equal(CheckState.Pending, WorkflowRunReader.Read(Runs(Workflow("ci"), Workflow("deploy", null, status))).State);

    [Theory]
    [InlineData("failure")]
    [InlineData("startup_failure")]
    [InlineData("timed_out")]
    [InlineData("cancelled")]
    [InlineData("stale")]
    public void Run_that_ended_without_success_is_red_with_its_name(string conclusion)
    {
        var runs = WorkflowRunReader.Read(Runs(Workflow("ci"), Workflow("deploy", conclusion)));

        Assert.Equal(CheckState.Red, runs.State);
        Assert.Equal(["deploy"], runs.Red);
    }

    [Fact]
    public void Run_that_waits_for_approval_is_pending_and_named_so()
    {
        var runs = WorkflowRunReader.Read(Runs(Workflow("ci"), Workflow("deploy", "action_required")));

        Assert.Equal((CheckState.Pending, true), (runs.State, runs.AwaitsApproval));
        Assert.False(WorkflowRunReader.Read(Runs(Workflow("ci"))).AwaitsApproval);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("something_new")]
    public void Unknown_end_is_pending(string? conclusion) =>
        Assert.Equal(CheckState.Pending, WorkflowRunReader.Read(Runs(Workflow("ci", conclusion))).State);

    [Fact]
    public void List_that_is_not_complete_is_pending() =>
        Assert.Equal(CheckState.Pending,
            WorkflowRunReader.Read("""{"total_count":101,"workflow_runs":[{"name":"ci","status":"completed","conclusion":"success"}]}""").State);
}
