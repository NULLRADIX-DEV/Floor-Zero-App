using System.Text.Json;
using FloorZero.Core;
using FloorZero.Core.Guarding;

namespace FloorZero.Host.Guarding;

// Request is null when the call of a known stage cannot be read
internal sealed record HookRequest(HookStage Stage, ToolRequest? Request, string? ToolUseId)
{
    public static async Task<HookRequest?> ReadAsync(Stream body, Guid sessionId, CancellationToken ct)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(body, new JsonDocumentOptions { MaxDepth = 64 }, ct);
            var root = document.RootElement;
            return StageOf(root.StringProperty("hook_event_name")) is { } stage
                ? new HookRequest(stage, CallOf(root, sessionId), root.StringProperty("tool_use_id"))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static HookStage? StageOf(string? name) => name switch
    {
        nameof(HookStage.PreToolUse) => HookStage.PreToolUse,
        nameof(HookStage.PermissionRequest) => HookStage.PermissionRequest,
        _ => null,
    };

    private static ToolRequest? CallOf(JsonElement root, Guid sessionId) =>
        root.StringProperty("tool_name") is { Length: > 0 } tool
        && root.StringProperty("cwd") is { } folder
        && root.ObjectProperty("tool_input") is { } input
            ? new ToolRequest(sessionId.ToString(), tool, input.Clone(), folder)
            : null;
}
