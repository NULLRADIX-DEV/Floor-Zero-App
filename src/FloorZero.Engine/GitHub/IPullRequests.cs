using FloorZero.Core.GitHub;

namespace FloorZero.Engine.GitHub;

public enum MergeResult { Merged, Changed, Refused }

public sealed record MergeOutcome(MergeResult Result, string? Reason = null);

public interface IPullRequests
{
    Task<PullRequest?> ViewAsync(string repo, int number, CancellationToken ct);

    Task<MergeOutcome> MergeAsync(string repo, int number, string commit, bool pastReview, CancellationToken ct);
}
