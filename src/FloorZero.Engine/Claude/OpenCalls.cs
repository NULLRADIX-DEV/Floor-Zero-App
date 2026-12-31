using FloorZero.Core.Events;

namespace FloorZero.Engine.Claude;

// A result only holds the number of its call, this adds the tool
internal sealed class OpenCalls
{
    private readonly Dictionary<string, string> _tools = [];

    public ClaudeEvent Name(ClaudeEvent claudeEvent)
    {
        if (claudeEvent is ToolCalled call) _tools[call.ToolUseId] = call.Tool;
        return claudeEvent is ToolFinished done && _tools.Remove(done.ToolUseId, out var tool)
            ? done with { Tool = tool }
            : claudeEvent;
    }
}
