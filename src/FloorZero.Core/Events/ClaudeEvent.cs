using System.Text.Json;

namespace FloorZero.Core.Events;

public abstract record ClaudeEvent;

public sealed record SessionStarted(string SessionId, string Model, string Version) : ClaudeEvent;

public sealed record TextDelta(string Text) : ClaudeEvent;

public sealed record AssistantText(string Text) : ClaudeEvent;

public sealed record ToolCalled(string ToolUseId, string Tool, JsonElement Input, bool FromSubagent) : ClaudeEvent;

public enum ToolApproval { NotAccepted, ByHook, ByOther }

// Refused: the call did not run
public sealed record ToolFinished(string ToolUseId, bool IsError, string Output, ToolApproval Approval = ToolApproval.NotAccepted,
    bool Refused = false, string Tool = "") : ClaudeEvent;

public sealed record LimitReported(string Status, DateTimeOffset? ResetsAt, double? Utilization, string? Window = null, bool UsesOverage = false) : ClaudeEvent;

public sealed record TurnEnded(string SessionId, bool IsError, string Result, decimal CostUsd, string? TerminalReason, int? ApiErrorStatus) : ClaudeEvent;

public sealed record ControlAnswered(string RequestId, bool Success) : ClaudeEvent;

// arrived, not read yet
public sealed record MessageQueued(string MessageId) : ClaudeEvent;

// replayed user message
public sealed record MessageAccepted(string MessageId) : ClaudeEvent;

public sealed record BackgroundTasksChanged(int Running) : ClaudeEvent;

public sealed record AccountUnusable(string Error) : ClaudeEvent;

public sealed record UnknownEvent(string Type) : ClaudeEvent;

public sealed record BrokenLine(string Error) : ClaudeEvent;
