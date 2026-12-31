namespace FloorZero.Engine.Accounts;

public sealed record RunResult(
    RunOutcome Outcome, string? SessionId, string? TranscriptPath, string Text, DateTimeOffset? RetryAt, IReadOnlyList<string> Undelivered);
