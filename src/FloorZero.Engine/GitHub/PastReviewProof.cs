using FloorZero.Core.GitHub;

namespace FloorZero.Engine.GitHub;

// Anything that cannot be proven counts as a missing check, so --admin never skips one
internal sealed class PastReviewProof(GhCalls gh)
{
    private const string NoProtection = "Branch not protected (HTTP 404)";

    // The pull request with Block Review or Behind where that is proven, otherwise unchanged
    public async Task<PullRequest> ApplyAsync(string repo, PullRequestReading reading, PullRequest pull, CancellationToken ct)
    {
        var branch = Uri.EscapeDataString(pull.BaseBranch);
        var rules = await gh.TryReadApiAsync($"repos/{repo}/rules/branches/{branch}?per_page=100", BranchRulesReader.FromRules, ct);
        if (rules is null || await ProtectionAsync(repo, branch, ct) is not { } protection) return pull;

        if (rules.UpToDate || protection.UpToDate)
        {
            var behindBy = await gh.TryReadApiAsync(
                $"repos/{repo}/compare/{branch}...{Uri.EscapeDataString(pull.Head)}?per_page=1", PullRequestReader.BehindBy, ct);
            if (behindBy is not 0) return pull with { Behind = behindBy > 0 };
        }

        var proven = rules.Checks.Concat(protection.Checks)
            .All(check => (check.ByActions ? reading.ActionChecks : reading.GreenChecks).Contains(check.Name));
        return proven ? pull with { Block = MergeBlock.Review } : pull;
    }

    private async Task<BranchRequirements?> ProtectionAsync(string repo, string branch, CancellationToken ct)
    {
        try
        {
            var result = await gh.RunAsync(["api", $"repos/{repo}/branches/{branch}/protection"], ct);
            if (result.ExitCode != 0 && result.Error.Contains(NoProtection, StringComparison.Ordinal))
            {
                return new BranchRequirements([], false);
            }

            return GhCalls.Parse(GhCalls.Output(result), BranchRulesReader.FromProtection);
        }
        catch (GhException)
        {
            return null;
        }
    }
}
