using FloorZero.Core.GitHub;

namespace FloorZero.Tests.Core;

public sealed class MergeDecisionTests
{
    private static readonly DateTimeOffset Reported = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly ReviewedState Reviewed = new("abc", "feature/cart", "main", Reported);
    private static readonly PullRequest Ready = new(7, true, false, false, "abc", "feature/cart", false, "main", CheckState.Green, [], false, false, false, MergeBlock.None);

    private static MergeAction After(PullRequest? pull, double minutes = 10) => MergeDecision.For(Reviewed, pull, Reported.AddMinutes(minutes));

    [Fact]
    public void Merged_reviewed_commit_is_done() =>
        Assert.IsType<MergeDone>(After(Ready with { Open = false, Merged = true }));

    [Fact]
    public void Merged_other_commit_asks_the_ceo() =>
        Assert.IsType<MergeAskCeo>(After(Ready with { Open = false, Merged = true, Head = "def" }));

    [Fact]
    public void Closed_pull_request_asks_the_ceo() =>
        Assert.IsType<MergeAskCeo>(After(Ready with { Open = false }));

    [Fact]
    public void Missing_pull_request_asks_the_ceo() =>
        Assert.IsType<MergeAskCeo>(After(null));

    [Fact]
    public void Moved_head_goes_back() =>
        Assert.IsType<MergeSendBack>(After(Ready with { Head = "def" }));

    [Fact]
    public void Other_head_branch_goes_back() =>
        Assert.IsType<MergeSendBack>(After(Ready with { HeadBranch = "feature/other" }));

    [Fact]
    public void Other_base_branch_goes_back() =>
        Assert.IsType<MergeSendBack>(After(Ready with { BaseBranch = "release" }));

    [Fact]
    public void Fork_goes_back() =>
        Assert.IsType<MergeSendBack>(After(Ready with { FromFork = true }));

    [Fact]
    public void Draft_goes_back() =>
        Assert.IsType<MergeSendBack>(After(Ready with { Draft = true }));

    [Fact]
    public void Conflicts_go_back_with_the_base_branch()
    {
        var action = Assert.IsType<MergeSendBack>(After(Ready with { Conflicts = true }));

        Assert.Contains("main", action.Text);
    }

    [Fact]
    public void Branch_behind_its_base_goes_back()
    {
        var action = Assert.IsType<MergeSendBack>(After(Ready with { Behind = true, Block = MergeBlock.Other }));

        Assert.Contains("main", action.Text);
    }

    [Fact]
    public void Red_check_goes_back_with_its_name()
    {
        var action = Assert.IsType<MergeSendBack>(After(Ready with { Checks = CheckState.Red, RedChecks = ["build", "lint"] }));

        Assert.Contains("build, lint", action.Text);
    }

    [Fact]
    public void Waiting_approval_asks_the_ceo_at_once()
    {
        var action = Assert.IsType<MergeAskCeo>(After(Ready with { Checks = CheckState.Pending, AwaitsApproval = true }, 1));

        Assert.Contains("GitHub wartet auf eine Freigabe für die Prüfungen", action.Text);
    }

    [Fact]
    public void Red_check_goes_back_before_an_approval() =>
        Assert.IsType<MergeSendBack>(After(Ready with { Checks = CheckState.Red, RedChecks = ["build"], AwaitsApproval = true }));

    [Fact]
    public void Pending_check_is_waited_for() =>
        Assert.IsType<MergeWait>(After(Ready with { Checks = CheckState.Pending }, 119));

    [Fact]
    public void Long_pending_check_asks_the_ceo()
    {
        var action = Assert.IsType<MergeAskCeo>(After(Ready with { Checks = CheckState.Pending }, 120));

        Assert.Contains("nicht fertig", action.Text);
        Assert.DoesNotContain("laufen", action.Text);
    }

    [Fact]
    public void No_check_yet_is_waited_for() =>
        Assert.IsType<MergeWait>(After(Ready with { Checks = CheckState.None }, 1));

    [Fact]
    public void No_check_after_two_minutes_is_merged() =>
        Assert.Equal(new MergeNow(false), After(Ready with { Checks = CheckState.None }, 2));

    [Fact]
    public void Block_of_github_asks_the_ceo() =>
        Assert.IsType<MergeAskCeo>(After(Ready with { Block = MergeBlock.Other }));

    [Fact]
    public void Green_pull_request_is_merged() =>
        Assert.Equal(new MergeNow(false), After(Ready));

    [Fact]
    public void Review_block_is_merged_past_review() =>
        Assert.Equal(new MergeNow(true), After(Ready with { Block = MergeBlock.Review }));

    [Fact]
    public void Unreviewed_commit_is_never_merged()
    {
        var pulls =
            from open in new[] { true, false }
            from merged in new[] { true, false }
            from checks in Enum.GetValues<CheckState>()
            from block in Enum.GetValues<MergeBlock>()
            select Ready with { Head = "def", Open = open, Merged = merged, Checks = checks, Block = block };

        Assert.All(pulls, pull => Assert.False(After(pull, 1000) is MergeNow or MergeDone));
    }
}
