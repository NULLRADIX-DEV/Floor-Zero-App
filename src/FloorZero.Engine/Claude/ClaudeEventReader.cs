using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Core;

namespace FloorZero.Engine.Claude;

internal static class ClaudeEventReader
{
    private static readonly JsonDocumentOptions ParseOptions = new() { MaxDepth = 1024 };
    private static readonly HashSet<string> AccountErrors =
        ["authentication_failed", "oauth_org_not_allowed", "account_on_hold", "verification_required", "billing_error"];

    private static readonly JsonElement EmptyInput = JsonDocument.Parse("{}").RootElement;

    public static IReadOnlyList<ClaudeEvent> Read(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(LoneSurrogates.Replace(line), ParseOptions);
            return Convert(document.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException or OverflowException)
        {
            return [new BrokenLine(exception.Message)];
        }
    }

    private static IReadOnlyList<ClaudeEvent> Convert(JsonElement root)
    {
        var type = root.StringProperty("type") ?? "";
        return type switch
        {
            "system" => [ReadSystem(root)],
            "stream_event" => [ReadStreamEvent(root)],
            "assistant" => ReadAssistant(root),
            "user" => ReadUser(root),
            "result" => [ReadResult(root)],
            "rate_limit_event" => ReadRateLimit(root),
            "command_lifecycle" => [ReadCommandLifecycle(root)],
            "control_response" => [ReadControlResponse(root)],
            _ => [new UnknownEvent(type)],
        };
    }

    private static ClaudeEvent ReadSystem(JsonElement root) =>
        root.StringProperty("subtype") switch
        {
            "init" => ReadInit(root),
            "background_tasks_changed" => ReadBackgroundTasks(root),
            _ => new UnknownEvent(SystemType(root)),
        };

    private static ClaudeEvent ReadInit(JsonElement root) =>
        new SessionStarted(
            root.StringProperty("session_id") ?? "",
            root.StringProperty("model") ?? "",
            root.StringProperty("claude_code_version") ?? "");

    // zero would end a run while work goes on
    private static ClaudeEvent ReadBackgroundTasks(JsonElement root) =>
        root.TryGetProperty("tasks", out var tasks) && tasks.ValueKind == JsonValueKind.Array
            ? new BackgroundTasksChanged(tasks.GetArrayLength())
            : new BrokenLine("background_tasks_changed without tasks");

    private static string SystemType(JsonElement root) =>
        root.StringProperty("subtype") is { } subtype ? $"system/{subtype}" : "system";

    private static ClaudeEvent ReadStreamEvent(JsonElement root)
    {
        var delta = root.ObjectProperty("event")?.ObjectProperty("delta");
        return delta?.StringProperty("type") == "text_delta" && delta.Value.StringProperty("text") is { } text
            ? new TextDelta(text)
            : new UnknownEvent("stream_event");
    }

    private static IReadOnlyList<ClaudeEvent> ReadAssistant(JsonElement root)
    {
        var message = root.ObjectProperty("message");
        var fromSubagent = root.StringProperty("parent_tool_use_id") is not null;
        var events = new List<ClaudeEvent>();
        foreach (var block in message?.ArrayProperty("content") ?? [])
        {
            switch (block.StringProperty("type"))
            {
                case "text" when block.StringProperty("text") is { } text:
                    events.Add(new AssistantText(text));
                    break;
                case "tool_use":
                    events.Add(new ToolCalled(
                        block.StringProperty("id") ?? "",
                        block.StringProperty("name") ?? "",
                        block.TryGetProperty("input", out var input) ? input.Clone() : EmptyInput,
                        fromSubagent));
                    break;
            }
        }

        if (root.StringProperty("error") is { } error && AccountErrors.Contains(error))
        {
            events.Add(new AccountUnusable(error));
        }

        return message is null && events.Count == 0 ? [new UnknownEvent("assistant")] : events;
    }

    private static IReadOnlyList<ClaudeEvent> ReadUser(JsonElement root)
    {
        if (root.BoolProperty("isReplay") == true)
        {
            return [new MessageAccepted(root.StringProperty("uuid") ?? "")];
        }

        var approvals = Approvals(root);
        var refused = Refused(root);
        var results = root.ObjectProperty("message")?.ArrayProperty("content")
            .Where(block => block.StringProperty("type") == "tool_result")
            .Select(block => ReadToolResult(block, approvals, refused))
            .ToList();

        return results is { Count: > 0 } ? results : [new UnknownEvent("user")];
    }

    private static ClaudeEvent ReadToolResult(JsonElement block, Dictionary<string, ToolApproval> approvals, HashSet<string> refused)
    {
        var id = block.StringProperty("tool_use_id") ?? "";
        var failed = block.BoolProperty("is_error") ?? false;
        return new ToolFinished(id, failed, ToolOutput(block), approvals.GetValueOrDefault(id), failed && refused.Contains(id));
    }

    private static Dictionary<string, ToolApproval> Approvals(JsonElement root) =>
        root.ArrayProperty("tool_result_meta")
            .GroupBy(entry => entry.StringProperty("id") ?? "")
            .Where(entries => entries.Key.Length > 0)
            .ToDictionary(entries => entries.Key, entries => Approval(entries.Select(entry => entry.ObjectProperty("permission_decision"))));

    // One acceptance from elsewhere outweighs every other entry
    private static ToolApproval Approval(IEnumerable<JsonElement?> entries)
    {
        var decisions = entries
            .Select(entry => (Decision: entry?.StringProperty("decision"), Source: entry?.StringProperty("source")))
            .ToList();
        if (decisions.Exists(entry => entry.Decision == "accept" && entry.Source != "hook"))
        {
            return ToolApproval.ByOther;
        }

        return decisions.TrueForAll(entry => entry is ("accept", "hook")) ? ToolApproval.ByHook : ToolApproval.NotAccepted;
    }

    private static HashSet<string> Refused(JsonElement root) =>
        root.ArrayProperty("tool_result_meta")
            .Where(entry => entry.StringProperty("refused_by") is not null
                || entry.ObjectProperty("permission_decision")?.StringProperty("decision") == "reject")
            .Select(entry => entry.StringProperty("id") ?? "")
            .Where(id => id.Length > 0)
            .ToHashSet();

    private static string ToolOutput(JsonElement block)
    {
        if (block.StringProperty("content") is { } text)
        {
            return text;
        }

        var parts = block.ArrayProperty("content").Select(part => part.StringProperty("text")).OfType<string>();
        return string.Join('\n', parts);
    }

    private static ClaudeEvent ReadResult(JsonElement root)
    {
        var terminalReason = root.StringProperty("terminal_reason");
        return new TurnEnded(
            root.StringProperty("session_id") ?? "",
            root.BoolProperty("is_error") ?? true,
            terminalReason is "aborted_tools" or "aborted_streaming" ? "" : ResultText(root),
            TurnCost(root),
            terminalReason,
            root.IntProperty("api_error_status"));
    }

    // total_cost_usd is a running total of the process, this one can be added up
    private static decimal TurnCost(JsonElement root) =>
        root.ObjectProperty("model_usage_since_last_result")?.EnumerateObject()
            .Sum(model => Math.Max(model.Value.DecimalProperty("costUSD") ?? 0, 0)) ?? 0;

    private static string ResultText(JsonElement root) =>
        root.StringProperty("result") ?? string.Join("; ", root.ArrayProperty("errors").Select(error => error.ToString()));

    private static IReadOnlyList<ClaudeEvent> ReadRateLimit(JsonElement root) =>
        root.ObjectProperty("rate_limit_info") is { } info
            ? RateLimitReader.Read(info)
            : [new UnknownEvent("rate_limit_event")];

    private static ClaudeEvent ReadCommandLifecycle(JsonElement root)
    {
        var state = root.StringProperty("state");
        if (state == "queued")
        {
            return new MessageQueued(root.StringProperty("command_uuid") ?? "");
        }

        return new UnknownEvent(state is null ? "command_lifecycle" : $"command_lifecycle/{state}");
    }

    private static ClaudeEvent ReadControlResponse(JsonElement root)
    {
        if (root.ObjectProperty("response") is not { } response || response.StringProperty("request_id") is not { } requestId)
        {
            return new UnknownEvent("control_response");
        }

        return new ControlAnswered(requestId, response.StringProperty("subtype") == "success");
    }
}
