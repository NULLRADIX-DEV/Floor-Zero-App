using System.Globalization;
using FloorZero.Core.GitHub;
using FloorZero.Core.Text;

namespace FloorZero.Engine.GitHub;

public sealed class PullRequests(GhRunner gh) : IPullRequests
{
    private const string PullFields =
        "number,state,isDraft,headRefOid,headRefName,isCrossRepository,baseRefName,statusCheckRollup,mergeable,mergeStateStatus,reviewDecision";
    private const string MethodFields = "mergeCommitAllowed,squashMergeAllowed,rebaseMergeAllowed";
    private const string NoSuchPull = "Could not resolve to a PullRequest";
    private const int MaxReasonBytes = 500;

    private readonly GhCalls _gh = new(gh);

    public async Task<PullRequest?> ViewAsync(string repo, int number, CancellationToken ct)
    {
        var result = await _gh.RunAsync(["pr", "view", Text(number), "--repo", repo, "--json", PullFields], ct);
        if (result.ExitCode != 0 && result.Error.Contains(NoSuchPull, StringComparison.Ordinal)) return null;

        var reading = GhCalls.Parse(GhCalls.Output(result), PullRequestReader.Read);
        if (!reading.Pull.Open || reading.Pull.Checks == CheckState.Red) return reading.Pull;

        var pull = await WithRunsAsync(repo, reading.Pull, ct);
        return reading.ReviewRequired && pull.Checks is CheckState.Green or CheckState.None
            ? await new PastReviewProof(_gh).ApplyAsync(repo, reading, pull, ct)
            : pull;
    }

    public async Task<MergeOutcome> MergeAsync(string repo, int number, string commit, bool pastReview, CancellationToken ct)
    {
        var answer = await _gh.RunAsync(["repo", "view", repo, "--json", MethodFields], ct);
        var allowedByRepo = GhCalls.Parse(GhCalls.Output(answer), PullRequestReader.MergeMethods);

        // GitHub lets some accounts merge past its rules, so look again right before
        var before = await ViewAsync(repo, number, ct);
        if (before is { Merged: true } && before.Head == commit) return new(MergeResult.Merged);
        if (before is null || before.Head != commit || !IsReady(before, pastReview)) return new(MergeResult.Changed);

        var method = await MethodAsync(repo, before.BaseBranch, allowedByRepo, ct);
        if (method is null) return Refused("Das Repository erlaubt für diesen Branch keine Art des Merges.");

        List<string> arguments = ["pr", "merge", Text(number), "--repo", repo, "--match-head-commit", commit, method];
        if (before.Block == MergeBlock.Review) arguments.Add("--admin");
        var (exitCode, error) = await _gh.TryAsync(arguments, ct);
        return await OutcomeAsync(repo, number, commit, exitCode, error, ct);
    }

    // Exit code 0 also stands for "queued" and for "somebody else merged it"
    private async Task<MergeOutcome> OutcomeAsync(string repo, int number, string commit, int? exitCode, string error, CancellationToken ct)
    {
        var mayHaveQueued = exitCode is 0 or null;
        PullRequest? after;
        try
        {
            after = await ViewAsync(repo, number, ct);
        }
        catch (GhException) when (mayHaveQueued)
        {
            await StopAutoMergeAsync(repo, number, ct);
            throw;
        }

        var note = mayHaveQueued && after is { Open: true } ? await StopAutoMergeAsync(repo, number, ct) : "";
        if (after is null) return Refused(error);
        if (after.Head != commit) return new(MergeResult.Changed);
        return after.Merged ? new(MergeResult.Merged) : Refused($"GitHub hat den PR nicht gemergt.{note} {error}");
    }

    private static bool IsReady(PullRequest pull, bool pastReview) =>
        pull is { Open: true, Draft: false, Conflicts: false, Behind: false, Checks: CheckState.Green or CheckState.None }
        && (pull.Block == MergeBlock.None || pull.Block == MergeBlock.Review && pastReview);

    private async Task<PullRequest> WithRunsAsync(string repo, PullRequest pull, CancellationToken ct)
    {
        WorkflowRuns runs;
        try
        {
            var path = $"repos/{repo}/actions/runs?head_sha={Uri.EscapeDataString(pull.Head)}&per_page=100";
            runs = await _gh.ReadApiAsync(path, WorkflowRunReader.Read, ct);
        }
        catch (GhException exception)
        {
            throw new GhException($"Die Läufe der Workflows sind nicht lesbar. {exception.Message}");
        }

        return runs.State == CheckState.Green
            ? pull
            : pull with { Checks = runs.State, RedChecks = runs.Red, AwaitsApproval = runs.AwaitsApproval };
    }

    private async Task<string?> MethodAsync(string repo, string baseBranch, IReadOnlyList<string> allowedByRepo, CancellationToken ct)
    {
        var path = $"repos/{repo}/rules/branches/{Uri.EscapeDataString(baseBranch)}?per_page=100";
        var allowedByRules = await _gh.TryReadApiAsync(path, BranchRulesReader.MergeMethods, ct);
        var method = allowedByRepo.FirstOrDefault(name => allowedByRules?.Contains(name) != false);
        return method is null ? null : $"--{method}";
    }

    // Auto-merge would otherwise merge a later, unreviewed push
    private async Task<string> StopAutoMergeAsync(string repo, int number, CancellationToken ct)
    {
        var (exitCode, _) = await _gh.TryAsync(["pr", "merge", Text(number), "--repo", repo, "--disable-auto"], ct);
        return exitCode == 0
            ? ""
            : " Er steht vielleicht in der Warteschlange von GitHub. Bitte prüfe auch, ob Auto-Merge noch an ist, und schalte ihn aus.";
    }

    private static MergeOutcome Refused(string reason) =>
        new(MergeResult.Refused, Utf8Limit.Cut(SecretRedactor.Redact(reason.Trim()), MaxReasonBytes));

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
