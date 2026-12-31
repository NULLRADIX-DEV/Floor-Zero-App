namespace FloorZero.Core.Events;

public sealed record EventDescription(string Kind, string Summary, string? Detail = null)
{
    public const string FailedRound = "Runde mit Fehler";

    // Null for events that are not kept
    public static EventDescription? Of(ClaudeEvent claudeEvent) => claudeEvent switch
    {
        SessionStarted started => new("session", $"Claude Code {started.Version}, {started.Model}", started.SessionId),
        AssistantText text => new("text", text.Text),
        ToolCalled call => new("tool", call.Tool, call.Input.GetRawText()),
        ToolFinished { Refused: true } refused =>
            new("tool_denied", refused.Tool, refused.Output),
        ToolFinished done => new(done.IsError ? "tool_error" : "tool_done", done.ToolUseId, done.Output),
        TurnEnded { IsError: true } failed => new("turn_error", FailedRound, failed.Result),
        TurnEnded turn => new("turn", "Runde fertig", turn.Result),
        LimitReported limit => new(LimitKind(limit), $"{limit.Window}: {limit.Status}"),
        AccountUnusable unusable => new("account", unusable.Error),
        BrokenLine broken => new("broken", broken.Error),
        _ => null,
    };

    // Extra cost counts first, work goes on then
    private static string LimitKind(LimitReported limit) =>
        limit.UsesOverage ? "limit_extra" : limit.Status == "rejected" ? "limit_reached" : "limit";
}
