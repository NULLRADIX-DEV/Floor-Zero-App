using System.Text.Json;

namespace FloorZero.Engine.Claude;

internal static class ClaudeInput
{
    public static string UserMessage(string messageId, string text) =>
        JsonSerializer.Serialize(new
        {
            type = "user",
            uuid = messageId,
            message = new { role = "user", content = text },
            parent_tool_use_id = (string?)null,
            priority = "next",
        });

    public static string Interrupt(string requestId) =>
        JsonSerializer.Serialize(new
        {
            type = "control_request",
            request_id = requestId,
            request = new { subtype = "interrupt" },
        });
}
