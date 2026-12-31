using FloorZero.Core.Events;
using FloorZero.Host.Guarding;

namespace FloorZero.Host.Sessions;

// Proves for every tool that may have run that the guard decided it
public sealed class GuardWatch(Guid sessionId, GuardSessions guard)
{
    private readonly Dictionary<string, string> _tools = [];

    // Null while nothing is wrong
    public string? Check(ClaudeEvent claudeEvent)
    {
        switch (claudeEvent)
        {
            case ToolCalled call:
                _tools[call.ToolUseId] = call.Tool;
                return null;
            case ToolFinished done when !Proven(done):
                return $"{_tools.GetValueOrDefault(done.ToolUseId, "Ein Werkzeug")} lief ohne den Wächter, die Sitzung wurde angehalten.";
            default:
                return null;
        }
    }

    // Without an acceptance a failed tool was denied or stopped
    private bool Proven(ToolFinished done) => done.Approval switch
    {
        ToolApproval.ByHook => guard.WasAsked(sessionId, done.ToolUseId),
        ToolApproval.NotAccepted => done.IsError,
        _ => false,
    };
}
