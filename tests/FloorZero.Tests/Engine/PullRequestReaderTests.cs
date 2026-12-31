using System.Text.Json;
using System.Text.Json.Nodes;
using FloorZero.Core.GitHub;
using FloorZero.Engine.GitHub;
using static FloorZero.Tests.Support.GhAnswers;

namespace FloorZero.Tests.Engine;

public sealed class PullRequestReaderTests
{
    private static PullRequest Read(string json) => PullRequestReader.Read(json).Pull;

    [Fact]
    public void Fields_are_read()
    {
        var pull = Read(Pull(draft: true, fork: true));

        Assert.Equal(
            (7, true, false, true, "abc", "feature/cart", true, "main", false, MergeBlock.None),
            (pull.Number, pull.Open, pull.Merged, pull.Draft, pull.Head, pull.HeadBranch, pull.FromFork, pull.BaseBranch, pull.Conflicts, pull.Block));
    }

    [Theory]
    [InlineData("MERGED", true)]
    [InlineData("CLOSED", false)]
    public void Finished_pull_request_is_not_open(string state, bool merged)
    {
        var pull = Read(Pull(state: state, mergeable: "UNKNOWN", mergeState: "UNKNOWN"));

        Assert.False(pull.Open);
        Assert.Equal(merged, pull.Merged);
    }

    [Fact]
    public void One_red_check_is_red()
    {
        var pull = Read(Pull([Run("build", "SUCCESS"), Run("test", "FAILURE"), Run("slow", null, "IN_PROGRESS"), Context("lint", "ERROR")]));

        Assert.Equal(CheckState.Red, pull.Checks);
        Assert.Equal(["test", "lint"], pull.RedChecks);
    }

    [Fact]
    public void Job_that_never_started_is_red()
    {
        var pull = Read(Pull([Run("linux", "FAILURE"), Run("windows", "FAILURE")], mergeState: "UNSTABLE"));

        Assert.Equal(CheckState.Red, pull.Checks);
        Assert.Equal(["linux", "windows"], pull.RedChecks);
    }

    [Theory]
    [InlineData("CANCELLED")]
    [InlineData("TIMED_OUT")]
    [InlineData("ACTION_REQUIRED")]
    [InlineData("STARTUP_FAILURE")]
    [InlineData("STALE")]
    public void Unsuccessful_end_is_red(string conclusion) =>
        Assert.Equal(CheckState.Red, Read(Pull([Run("build", conclusion)])).Checks);

    [Fact]
    public void Skipped_check_is_green() =>
        Assert.Equal(CheckState.Green,
            Read(Pull([Run("build", "SUCCESS"), Run("docs", "SKIPPED"), Run("size", "NEUTRAL"), Context("lint", "SUCCESS")])).Checks);

    [Fact]
    public void Unknown_state_is_pending()
    {
        object[] unknown =
        [
            Run("build", "SOMETHING_NEW"), Run("build", null, "QUEUED"), Context("lint", "EXPECTED"), Context("lint", "SOMETHING_NEW"),
            new { __typename = "SomethingNew" },
        ];

        Assert.All(unknown, check => Assert.Equal(CheckState.Pending, Read(Pull([check])).Checks));
    }

    [Theory]
    [InlineData("UNKNOWN", "CLEAN")]
    [InlineData("MERGEABLE", "UNKNOWN")]
    public void Computing_merge_state_is_pending(string mergeable, string mergeState) =>
        Assert.Equal(CheckState.Pending, Read(Pull([Run("build", "SUCCESS")], mergeable: mergeable, mergeState: mergeState)).Checks);

    [Fact]
    public void No_checks_is_none() =>
        Assert.Equal(CheckState.None, Read(Pull()).Checks);

    [Theory]
    [InlineData("CONFLICTING", "DIRTY")]
    [InlineData("CONFLICTING", "UNKNOWN")]
    [InlineData("UNKNOWN", "DIRTY")]
    public void Conflicts_are_read(string mergeable, string mergeState) =>
        Assert.True(Read(Pull(mergeable: mergeable, mergeState: mergeState)).Conflicts);

    [Theory]
    [InlineData("BLOCKED", MergeBlock.Other)]
    [InlineData("BEHIND", MergeBlock.None)]
    [InlineData("HAS_HOOKS", MergeBlock.None)]
    public void Only_a_blocked_pull_request_has_a_block(string mergeState, MergeBlock block) =>
        Assert.Equal(block, Read(Pull(mergeState: mergeState, review: "REVIEW_REQUIRED")).Block);

    [Fact]
    public void Green_names_leave_out_a_name_that_is_not_green_everywhere()
    {
        var reading = PullRequestReader.Read(Pull([Run("build", "SUCCESS"), Run("test", "SUCCESS"), Context("test", "PENDING")]));

        Assert.Equal(["build"], reading.GreenChecks);
    }

    [Theory]
    [InlineData("statusCheckRollup")]
    [InlineData("isDraft")]
    [InlineData("mergeable")]
    [InlineData("mergeStateStatus")]
    public void Missing_field_is_never_good_news(string field)
    {
        var missing = JsonNode.Parse(Pull())!.AsObject();
        missing.Remove(field);
        var empty = JsonNode.Parse(Pull())!.AsObject();
        empty[field] = null;

        Assert.Throws<JsonException>(() => Read(missing.ToJsonString()));
        Assert.Throws<JsonException>(() => Read(empty.ToJsonString()));
    }

    [Theory]
    [InlineData("UNSTABLE", "MERGEABLE")]
    [InlineData("SOMETHING_NEW", "MERGEABLE")]
    [InlineData("CLEAN", "SOMETHING_NEW")]
    public void State_that_is_not_known_to_be_done_is_pending(string mergeState, string mergeable) =>
        Assert.Equal(CheckState.Pending, Read(Pull([Run("build", "SUCCESS")], mergeable: mergeable, mergeState: mergeState)).Checks);

    [Fact]
    public void Branch_that_github_calls_behind_is_behind()
    {
        Assert.True(Read(Pull(mergeState: "BEHIND")).Behind);
        Assert.False(Read(Pull()).Behind);
    }
}
