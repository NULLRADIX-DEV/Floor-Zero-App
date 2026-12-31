using FloorZero.Core.Sessions;

namespace FloorZero.Data;

public sealed record StoredSession(
    Guid Id, SessionState State, string? HoldReason, string WorkFolder, string? ClaudeSessionId, IReadOnlyList<string> Pending,
    DateTime LastSeenAt)
{
    public string? Model { get; init; }

    public decimal? MaxBudgetUsd { get; init; }
}
