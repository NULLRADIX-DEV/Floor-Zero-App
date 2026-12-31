using FloorZero.Core.GitHub;
using FloorZero.Engine;
using FloorZero.Engine.GitHub;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.GhAnswers;

namespace FloorZero.Tests.Engine;

public sealed class PullRequestsTests
{
    private const string Repo = "acme/shop";
    private const string Fields =
        "number,state,isDraft,headRefOid,headRefName,isCrossRepository,baseRefName,statusCheckRollup,mergeable,mergeStateStatus,reviewDecision";

    private readonly List<string> _calls = [];
    private readonly Dictionary<string, Queue<ProcessOutput>> _answers = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public PullRequestsTests()
    {
        Answer("api repos/acme/shop/actions/runs", Runs());
        Answer("api repos/acme/shop/rules/branches/main", "[]");
        Answer("api repos/acme/shop/compare", """{ "behind_by": 0 }""");
    }

    private PullRequests Pulls => new((arguments, _) =>
    {
        var call = string.Join(' ', arguments);
        _calls.Add(call);
        var answers = _answers.Where(entry => call.StartsWith(entry.Key, StringComparison.Ordinal))
                .OrderByDescending(entry => entry.Key.Length).Select(entry => entry.Value).FirstOrDefault()
            ?? throw new InvalidOperationException($"unexpected call: {call}");
        return Task.FromResult(answers.Count > 1 ? answers.Dequeue() : answers.Peek());
    });

    private void Answer(string start, params string[] outputs) =>
        _answers[start] = new(outputs.Select(output => new ProcessOutput(0, output, "")));

    private void Fail(string start, string error) => _answers[start] = new([new ProcessOutput(1, "", error)]);

    private void BlockedForReview(params object[] checks) =>
        Answer("pr view", Blocked(checks.Length > 0 ? checks : [Run("build", "SUCCESS"), Context("lint", "SUCCESS")]));

    private static string Blocked(params object[] checks) => Pull(checks, mergeState: "BLOCKED", review: "REVIEW_REQUIRED");

    private async Task<MergeBlock> BlockAsync() => (await Pulls.ViewAsync(Repo, 7, Ct))!.Block;

    private async Task<MergeResult> MergeAsync(bool pastReview = false) => (await OutcomeAsync(pastReview)).Result;

    private Task<MergeOutcome> OutcomeAsync(bool pastReview = false) => Pulls.MergeAsync(Repo, 7, "abc", pastReview, Ct);

    // Open before the merge, then the states the later looks see
    private void Looks(params string[] after) => Answer("pr view", [Pull(), .. after]);

    private void Mergeable(params string[] after)
    {
        Answer("repo view", Methods());
        Answer("pr merge", "");
        Looks(after.Length > 0 ? after : [Pull(state: "MERGED")]);
    }

    private IEnumerable<string> Merges => _calls.Where(call => call.StartsWith("pr merge", StringComparison.Ordinal));

    [Fact]
    public async Task View_asks_for_the_fields()
    {
        Answer("pr view", Pull());

        await Pulls.ViewAsync(Repo, 7, Ct);

        Assert.Equal(
            [$"pr view 7 --repo acme/shop --json {Fields}", "api repos/acme/shop/actions/runs?head_sha=abc&per_page=100"],
            _calls);
    }

    [Fact]
    public async Task Missing_pull_request_is_null()
    {
        Fail("pr view", "GraphQL: Could not resolve to a PullRequest with the number of 7. (repository.pullRequest)");

        Assert.Null(await Pulls.ViewAsync(Repo, 7, Ct));
    }

    [Theory]
    [InlineData("error connecting to api.github.com")]
    [InlineData("GraphQL: Could not resolve to a Repository with the name 'acme/shop'. (repository)")]
    public async Task Other_view_error_is_thrown(string text)
    {
        Fail("pr view", text);

        var error = await Assert.ThrowsAsync<GhException>(() => Pulls.ViewAsync(Repo, 7, Ct));

        Assert.Contains(text, error.Message);
    }

    [Fact]
    public async Task Unreadable_answer_is_an_error()
    {
        Answer("pr view", "no json");

        await Assert.ThrowsAsync<GhException>(() => Pulls.ViewAsync(Repo, 7, Ct));
    }

    [Fact]
    public async Task Error_text_holds_no_token()
    {
        var token = TestSecret.GitHubToken();
        Fail("pr view", $"HTTP 401: Bad credentials for {token}");

        var error = await Assert.ThrowsAsync<GhException>(() => Pulls.ViewAsync(Repo, 7, Ct));

        Assert.DoesNotContain(token, error.ToString());
        Assert.Contains("Bad credentials", error.Message);
    }

    [Fact]
    public async Task Review_block_with_green_required_checks_is_past_review()
    {
        BlockedForReview();
        Answer("api repos/acme/shop/rules/branches/main", Rules("build"));
        Answer("api repos/acme/shop/branches/main/protection", Protection("lint"));

        Assert.Equal(MergeBlock.Review, await BlockAsync());
    }

    [Fact]
    public async Task Ruleset_without_branch_protection_is_past_review()
    {
        BlockedForReview();
        Answer("api repos/acme/shop/rules/branches/main", Rules("build"));
        Fail("api repos/acme/shop/branches/main/protection", "gh: Branch not protected (HTTP 404)");

        Assert.Equal(MergeBlock.Review, await BlockAsync());
    }

    [Theory]
    [InlineData("rules")]
    [InlineData("protection")]
    public async Task Missing_required_check_is_never_skipped(string source)
    {
        BlockedForReview();
        Answer("api repos/acme/shop/rules/branches/main", source == "rules" ? Rules("build", "deploy") : "[]");
        Answer("api repos/acme/shop/branches/main/protection", source == "protection" ? Protection("deploy") : Protection());

        Assert.Equal(MergeBlock.Other, await BlockAsync());
    }

    [Theory]
    [InlineData("api repos/acme/shop/rules")]
    [InlineData("api repos/acme/shop/branches")]
    public async Task Unreadable_rules_are_no_review_block(string unreadable)
    {
        BlockedForReview();
        Answer("api repos/acme/shop/rules/branches/main", "[]");
        Answer("api repos/acme/shop/branches/main/protection", Protection());
        _answers.Remove(_answers.Keys.Single(key => key.StartsWith(unreadable, StringComparison.Ordinal)));
        Fail(unreadable, "gh: Not Found (HTTP 404)");

        Assert.Equal(MergeBlock.Other, await BlockAsync());
    }

    [Fact]
    public async Task Block_without_a_missing_review_is_not_asked_for_rules()
    {
        Answer("pr view", Pull(mergeState: "BLOCKED", review: "CHANGES_REQUESTED"));

        Assert.Equal(MergeBlock.Other, await BlockAsync());
        Assert.DoesNotContain(_calls, call => call.Contains("rules", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Unprotected_repo_is_not_asked_for_rules()
    {
        Answer("pr view", Pull([Run("build", "SUCCESS")]));

        Assert.Equal(MergeBlock.None, await BlockAsync());
        Assert.DoesNotContain(_calls, call => call.Contains("rules", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Base_branch_is_escaped_in_the_address()
    {
        Answer("pr view", Pull(mergeState: "BLOCKED", review: "REVIEW_REQUIRED").Replace("\"main\"", "\"release/1#2\""));
        Answer("api repos/acme/shop/rules/branches/release%2F1%232", "[]");
        Answer("api repos/acme/shop/branches/release%2F1%232/protection", Protection());

        Assert.Equal(MergeBlock.Review, await BlockAsync());
    }

    private async Task<PullRequest> ViewAsync() => Assert.IsType<PullRequest>(await Pulls.ViewAsync(Repo, 7, Ct));

    [Fact]
    public async Task Job_that_is_not_created_yet_is_waited_for()
    {
        Answer("pr view", Pull([Run("build", "SUCCESS")]));
        Answer("api repos/acme/shop/actions/runs", Runs(Workflow("ci", null, "in_progress")));

        Assert.Equal(CheckState.Pending, (await ViewAsync()).Checks);
    }

    [Fact]
    public async Task Workflow_without_a_job_is_red()
    {
        Answer("pr view", Pull());
        Answer("api repos/acme/shop/actions/runs", Runs(Workflow("ci", "startup_failure")));

        var pull = await ViewAsync();

        Assert.Equal(CheckState.Red, pull.Checks);
        Assert.Equal(["ci"], pull.RedChecks);
    }

    [Theory]
    [InlineData("error")]
    [InlineData("no json")]
    [InlineData("{}")]
    public async Task Unreadable_runs_are_an_error_that_names_the_reason(string answer)
    {
        Answer("pr view", Pull([Run("build", "SUCCESS")]));
        if (answer == "error") Fail("api repos/acme/shop/actions/runs", "gh: Not Found (HTTP 404)");
        else Answer("api repos/acme/shop/actions/runs", answer);

        var error = await Assert.ThrowsAsync<GhException>(ViewAsync);

        Assert.Contains("Workflow", error.Message);
        Assert.Contains(answer == "error" ? "HTTP 404" : "nicht lesen", error.Message);
    }

    [Fact]
    public async Task Unstable_without_checks_shows_the_failed_workflow()
    {
        Answer("pr view", Pull(mergeState: "UNSTABLE"));
        Answer("api repos/acme/shop/actions/runs", Runs(Workflow("ci", "startup_failure")));

        var pull = await ViewAsync();

        Assert.Equal(CheckState.Red, pull.Checks);
        Assert.Equal(["ci"], pull.RedChecks);
    }

    [Fact]
    public async Task Unstable_without_checks_shows_the_waiting_approval()
    {
        Answer("pr view", Pull(mergeState: "UNSTABLE"));
        Answer("api repos/acme/shop/actions/runs", Runs(Workflow("ci", "action_required")));

        var pull = await ViewAsync();

        Assert.Equal((CheckState.Pending, true), (pull.Checks, pull.AwaitsApproval));
    }

    [Fact]
    public async Task Gap_between_jobs_of_a_protected_repo_is_no_question()
    {
        BlockedForReview(Run("build", "SUCCESS"));
        Answer("api repos/acme/shop/actions/runs", Runs(Workflow("ci", null, "queued")));

        var pull = await ViewAsync();

        Assert.Equal(CheckState.Pending, pull.Checks);
        Assert.DoesNotContain(_calls, call => call.Contains("rules", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0, false, MergeBlock.Review)]
    [InlineData(2, true, MergeBlock.Other)]
    public async Task Up_to_date_rule_is_compared_with_the_base(int behindBy, bool behind, MergeBlock block)
    {
        BlockedForReview();
        Answer("api repos/acme/shop/branches/main/protection",
            """{ "url": "https://example.org/p", "required_status_checks": { "strict": true, "contexts": [ "build" ] } }""");
        Answer("api repos/acme/shop/compare/main...abc", $$"""{ "behind_by": {{behindBy}}, "ahead_by": 1 }""");

        var pull = await ViewAsync();

        Assert.Equal((behind, block), (pull.Behind, pull.Block));
    }

    [Fact]
    public async Task Unreadable_comparison_is_no_review_block()
    {
        BlockedForReview();
        Answer("api repos/acme/shop/branches/main/protection",
            """{ "url": "https://example.org/p", "required_status_checks": { "strict": true, "contexts": [] } }""");
        Answer("api repos/acme/shop/compare/main...abc", "{}");

        Assert.Equal(MergeBlock.Other, await BlockAsync());
    }

    [Theory]
    [InlineData("status")]
    [InlineData("foreign run")]
    [InlineData("actions run")]
    public async Task Check_bound_to_actions_needs_an_actions_run(string reporter)
    {
        var check = reporter switch
        {
            "status" => Context("build", "SUCCESS"),
            "foreign run" => Job("build", workflow: ""),
            _ => Job("build"),
        };
        BlockedForReview(check);
        Answer("api repos/acme/shop/branches/main/protection",
            """{ "url": "https://example.org/p", "required_status_checks": { "checks": [ { "context": "build", "app_id": 15368 } ] } }""");

        Assert.Equal(reporter == "actions run" ? MergeBlock.Review : MergeBlock.Other, await BlockAsync());
    }

    [Fact]
    public async Task Merge_names_the_commit()
    {
        Mergeable();

        Assert.Equal(MergeResult.Merged, await MergeAsync());

        Assert.Equal(["pr merge 7 --repo acme/shop --match-head-commit abc --merge"], Merges);
        Assert.StartsWith("pr view", _calls[^1]);
    }

    [Theory]
    [InlineData(false, true, true, "--squash")]
    [InlineData(false, false, true, "--rebase")]
    public async Task Squash_only_repo_is_squashed(bool merge, bool squash, bool rebase, string kind)
    {
        Mergeable();
        Answer("repo view", Methods(merge, squash, rebase));

        await MergeAsync();

        Assert.EndsWith(kind, Assert.Single(Merges));
    }

    [Fact]
    public async Task Method_the_rules_forbid_is_not_used()
    {
        Mergeable();
        Answer("api repos/acme/shop/rules/branches/main",
            """[ { "type": "pull_request", "parameters": { "allowed_merge_methods": [ "squash" ] } } ]""");

        await MergeAsync();

        Assert.EndsWith("--squash", Assert.Single(Merges));
    }

    [Fact]
    public async Task Unreadable_rules_leave_the_method_to_the_repo()
    {
        Mergeable();
        Fail("api repos/acme/shop/rules/branches/main", "gh: Not Found (HTTP 404)");

        await MergeAsync();

        Assert.EndsWith("--merge", Assert.Single(Merges));
    }

    [Theory]
    [InlineData(true, "--merge --admin")]
    [InlineData(false, "--merge")]
    public async Task Only_past_review_uses_admin(bool blocked, string end)
    {
        Mergeable();
        if (blocked)
        {
            Answer("pr view", Blocked(Run("build", "SUCCESS")), Pull(state: "MERGED"));
            Answer("api repos/acme/shop/branches/main/protection", Protection("build"));
        }

        await MergeAsync(pastReview: true);

        Assert.EndsWith(end, Assert.Single(Merges));
    }

    public static TheoryData<string, bool> StatesThatAreNotMerged() => new()
    {
        { Pull([Run("build", "FAILURE")]), true },
        { Pull([Run("build", null, "IN_PROGRESS")]), true },
        { Pull(mergeState: "UNKNOWN"), false },
        { Pull(mergeState: "BLOCKED", review: "CHANGES_REQUESTED"), true },
        { Pull(mergeState: "BLOCKED", review: "REVIEW_REQUIRED"), false },
        { Pull(mergeState: "BEHIND"), false },
        { Pull(mergeState: "DIRTY"), false },
        { Pull(draft: true), false },
        { Pull(state: "CLOSED"), false },
    };

    [Theory]
    [MemberData(nameof(StatesThatAreNotMerged))]
    public async Task Changed_state_is_not_merged(string look, bool pastReview)
    {
        Mergeable();
        Answer("pr view", look);
        Fail("api repos/acme/shop/branches/main/protection", "gh: Branch not protected (HTTP 404)");

        var outcome = await OutcomeAsync(pastReview);

        Assert.Equal(new MergeOutcome(MergeResult.Changed), outcome);
        Assert.Empty(Merges);
    }

    [Theory]
    [InlineData("abc", MergeResult.Merged)]
    [InlineData("def", MergeResult.Changed)]
    public async Task Pull_request_merged_before_is_not_merged_again(string head, MergeResult result)
    {
        Mergeable();
        Answer("pr view", Pull(state: "MERGED", head: head));

        Assert.Equal(result, await MergeAsync());
        Assert.Empty(Merges);
    }

    [Fact]
    public async Task Missing_pull_request_is_looked_at_again()
    {
        Mergeable();
        Fail("pr view", "GraphQL: Could not resolve to a PullRequest with the number of 7.");

        Assert.Equal(MergeResult.Changed, await MergeAsync());
        Assert.Empty(Merges);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(null)]
    public async Task Failed_read_after_the_merge_stops_auto_merge_first(int? exitCode)
    {
        var looks = 0;
        var pulls = new PullRequests((arguments, _) =>
        {
            _calls.Add(string.Join(' ', arguments));
            if (arguments[1] == "view" && arguments[0] == "pr" && ++looks > 1) throw new GhException("offline");
            if (arguments[1] == "merge" && arguments[^1] != "--disable-auto" && exitCode is null) throw new GhException("timeout");
            var answer = arguments[0] switch
            {
                "repo" => Methods(),
                "pr" => Pull(),
                _ => arguments[1].Contains("actions", StringComparison.Ordinal) ? Runs() : "[]",
            };
            return Task.FromResult(new ProcessOutput(0, answer, ""));
        });

        await Assert.ThrowsAsync<GhException>(() => pulls.MergeAsync(Repo, 7, "abc", false, Ct));

        Assert.Equal("pr merge 7 --repo acme/shop --disable-auto", Merges.Last());
    }

    [Fact]
    public async Task Queued_pull_request_is_not_merged()
    {
        Mergeable(Pull());

        Assert.Equal(MergeResult.Refused, await MergeAsync());

        Assert.Equal("pr merge 7 --repo acme/shop --disable-auto", Merges.Last());
    }

    [Fact]
    public async Task Auto_merge_that_stays_on_is_named()
    {
        Mergeable(Pull());
        _answers["pr merge"] = new([new ProcessOutput(0, "", ""), new ProcessOutput(1, "", "no")]);

        var outcome = await OutcomeAsync();

        Assert.Contains("Auto-Merge", outcome.Reason);
        Assert.Contains("Warteschlange", outcome.Reason);
    }

    [Fact]
    public async Task Merge_of_another_commit_is_not_ours()
    {
        Mergeable(Pull(state: "MERGED", head: "def"));

        Assert.Equal(MergeResult.Changed, await MergeAsync());
        Assert.Single(Merges);
    }

    [Fact]
    public async Task Error_after_a_merge_counts_as_merged()
    {
        Mergeable();
        Fail("pr merge", "connection reset");

        Assert.Equal(MergeResult.Merged, await MergeAsync());
    }

    [Fact]
    public async Task Timeout_of_the_merge_is_read_again()
    {
        var merged = false;
        var pulls = new PullRequests((arguments, _) =>
        {
            if (arguments[1] == "merge")
            {
                merged = true;
                throw new GhException("gh hat nicht geantwortet");
            }

            var answer = arguments[0] switch
            {
                "repo" => Methods(),
                "pr" => Pull(state: merged ? "MERGED" : "OPEN"),
                _ => arguments[1].Contains("actions", StringComparison.Ordinal) ? Runs() : "[]",
            };
            return Task.FromResult(new ProcessOutput(0, answer, ""));
        });

        Assert.Equal(MergeResult.Merged, (await pulls.MergeAsync(Repo, 7, "abc", false, Ct)).Result);
    }

    [Theory]
    [InlineData("OPEN")]
    [InlineData("MERGED")]
    public async Task Moved_head_is_reported(string state)
    {
        Mergeable(Pull(state: state, head: "def"));
        Fail("pr merge", "Head branch was modified. Review and try the merge again.");

        Assert.Equal(MergeResult.Changed, await MergeAsync());
    }

    [Fact]
    public async Task Merge_that_github_refuses_is_refused_with_the_reason()
    {
        Mergeable(Pull());
        var token = TestSecret.GitHubToken();
        Fail("pr merge", $"Pull request is not mergeable {token} " + new string('x', 5000));

        var outcome = await OutcomeAsync();

        Assert.Equal(MergeResult.Refused, outcome.Result);
        Assert.Contains("not mergeable", outcome.Reason);
        Assert.DoesNotContain(token, outcome.Reason);
        Assert.True(outcome.Reason!.Length <= 500);
    }

    [Fact]
    public async Task Repo_that_allows_no_merge_is_refused()
    {
        Mergeable();
        Answer("repo view", Methods(false, false, false));

        Assert.Equal(MergeResult.Refused, await MergeAsync());
        Assert.Empty(Merges);
    }
}
