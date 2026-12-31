namespace FloorZero.Core.Firm;

// Park reason, time and question belong to the new state and are written as given. Every other null leaves the column
public sealed record OrderChange(OrderState State)
{
    public ParkReason? ParkReason { get; init; }

    public DateTimeOffset? NotBefore { get; init; }

    // Stored as a blocking question of the order
    public string? Question { get; init; }

    public string? Branch { get; init; }

    public string? BaseBranch { get; init; }

    public string? Commit { get; init; }

    public int? PullRequest { get; init; }

    public string? Proof { get; init; }

    public ReviewVerdict? Verdict { get; init; }

    public int? Reminders { get; init; }

    public int? Rounds { get; init; }

    public IReadOnlyList<NewMessage> Messages { get; init; } = [];
}
