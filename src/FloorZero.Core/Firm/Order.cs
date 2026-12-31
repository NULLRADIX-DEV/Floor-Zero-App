namespace FloorZero.Core.Firm;

public enum OrderKind { Work, Lead, Review }

public enum OrderPlace { Worktree, Empty, Folder }

public enum OrderState { Waiting, Running, NeedsCeo, InReview, Parked, Done, CheckedOff, Cancelled }

public enum ParkReason { Alarm, Accounts, Offline, Budget, Orders, Stopped, Stuck }

public enum ReviewCheck { Runs, Logic }

public enum ReviewVerdict { Passed, Changes }

public sealed record Order(Guid Id, long Number, Guid TopicId, Guid? ParentId, OrderKind Kind, OrderPlace Place, Guid? ProjectId,
    string? Folder, Guid DeviceId, Guid PersonId, Guid DelegatedBy, string Title, string CeoText, string Brief, OrderState State,
    DateTimeOffset CreatedAt, DateTimeOffset ChangedAt)
{
    public IReadOnlyList<string> Writable { get; init; } = [];

    public ParkReason? ParkReason { get; init; }

    public DateTimeOffset? NotBefore { get; init; }

    public Guid? SessionId { get; init; }

    public string? Branch { get; init; }

    public string? BaseBranch { get; init; }

    public string? Commit { get; init; }

    public int? PullRequest { get; init; }

    // In a review: the text of the verdict
    public string? Proof { get; init; }

    public ReviewCheck? Check { get; init; }

    public ReviewVerdict? Verdict { get; init; }

    public int Reminders { get; init; }

    public int Rounds { get; init; }
}
