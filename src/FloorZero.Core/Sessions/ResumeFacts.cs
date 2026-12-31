namespace FloorZero.Core.Sessions;

public sealed record ResumeFacts(
    SessionState State, string? HoldReason, bool WorktreeExists, bool HasClaudeSession, bool TranscriptFound, bool HasPending);
