namespace FloorZero.Core.GitHub;

public enum CheckState { None, Pending, Green, Red }

// why GitHub itself refuses
public enum MergeBlock { None, Review, Other }

public sealed record PullRequest(int Number, bool Open, bool Merged, bool Draft, string Head, string HeadBranch, bool FromFork, string BaseBranch,
    CheckState Checks, IReadOnlyList<string> RedChecks, bool Conflicts, bool Behind, bool AwaitsApproval, MergeBlock Block);
