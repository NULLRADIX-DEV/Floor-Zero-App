using System.Text.Json;

namespace FloorZero.Tests.Support;

public static class FakeClaudeScript
{
    public const string Accept = """{"acceptInput":true}""";

    public const string Hang = """{"sleepMs":60000}""";

    public const string Crash = """{"exit":1}""";

    public const string Hold = """{"holdInput":true}""";

    public const string AcceptHeld = """{"acceptHeld":true}""";

    public const string QueueHeld = """{"queueHeld":true}""";

    public const string WaitInput = """{"waitInput":true}""";

    public const string WaitInterrupt = """{"waitInterrupt":true}""";

    public const string AnswerInterrupt = """{"answerInterrupt":true}""";

    // Logged, so a test knows that everything before it was written
    public const string Mark = """{"mark":true}""";

    // Into the work folder of claude
    public static string WriteFile(string name, string content = "x") => JsonSerializer.Serialize(new { writeFile = name, content });

    public static string Init(string sessionId) =>
        Emit(new { type = "system", subtype = "init", session_id = sessionId, model = "haiku", claude_code_version = "2.1.349", permissionMode = "default", capabilities = Array.Empty<string>() });

    public static string Tasks(int running) => Emit(TasksPayload(running));

    public static string TasksLine(int running) => JsonSerializer.Serialize(TasksPayload(running));

    public static string Aborted() =>
        Emit(new { type = "result", subtype = "error_during_execution", session_id = "s", is_error = true, terminal_reason = "aborted_tools" });

    public static string TextDelta(string text) =>
        Emit(new { type = "stream_event", @event = new { type = "content_block_delta", delta = new { type = "text_delta", text } } });

    public static string Result(string text, bool isError = false) => Emit(ResultPayload(text, isError));

    public static string ResultLine(string text, bool isError = false) => JsonSerializer.Serialize(ResultPayload(text, isError));

    public static string ResultWithStatus(string text, int apiErrorStatus) => Emit(StatusPayload(text, apiErrorStatus));

    public static string ResultWithStatusLine(string text, int apiErrorStatus) => JsonSerializer.Serialize(StatusPayload(text, apiErrorStatus));

    public static string Limit(string status, DateTimeOffset resetsAt, string window = "five_hour", bool overage = false) => Emit(LimitPayload(status, resetsAt, window, overage));

    public static string LimitLine(string status, DateTimeOffset resetsAt, string window = "five_hour", bool overage = false) =>
        JsonSerializer.Serialize(LimitPayload(status, resetsAt, window, overage));

    public static string Unusable(string error) =>
        Emit(new { type = "assistant", error, message = new { role = "assistant", content = Array.Empty<string>() } });

    public static string ToolResult(string text) =>
        Emit(new { type = "user", message = new { role = "user", content = new[] { new { type = "tool_result", tool_use_id = "t1", content = text } } } });

    public static string ToolUse(string name, object input) =>
        Emit(new { type = "assistant", message = new { role = "assistant", content = new[] { new { type = "tool_use", id = "t1", name, input } } } });

    public static string CostlyResult(string text, decimal costUsd) => Emit(new
    {
        type = "result",
        subtype = "success",
        session_id = "s",
        is_error = false,
        result = text,
        model_usage_since_last_result = new { haiku = new { costUSD = costUsd } },
    });

    // The meta says who allowed the tool
    public static string ToolDone(string toolUseId, bool byHook = true, bool isError = false) => Emit(new
    {
        type = "user",
        message = new { role = "user", content = new[] { new { type = "tool_result", tool_use_id = toolUseId, content = "x", is_error = isError } } },
        tool_result_meta = byHook ? new[] { new { id = toolUseId, permission_decision = new { decision = "accept", source = "hook" } } } : [],
    });

    public static string Hook(string stage, string toolUseId, string tool, object input) =>
        JsonSerializer.Serialize(new { hook = new { session_id = "claude-1", hook_event_name = stage, tool_use_id = toolUseId, tool_name = tool, tool_input = input } });

    // Several lines in one write, so the reader gets them together
    public static string Raw(params string[] lines) => JsonSerializer.Serialize(new { raw = string.Join("\n", lines) + "\n" });

    public static string AcceptHeldAfter(params string[] lines) => JsonSerializer.Serialize(new { acceptHeld = true, before = string.Join("\n", lines) + "\n" });

    private static object TasksPayload(int running) =>
        new { type = "system", subtype = "background_tasks_changed", tasks = Enumerable.Range(0, running).Select(index => new { id = $"task-{index}" }) };

    private static object ResultPayload(string text, bool isError) =>
        new { type = "result", subtype = "success", session_id = "s", is_error = isError, result = text, total_cost_usd = 0.01 };

    private static object StatusPayload(string text, int apiErrorStatus) =>
        new { type = "result", subtype = "success", session_id = "s", is_error = true, result = text, api_error_status = apiErrorStatus };

    private static object LimitPayload(string status, DateTimeOffset resetsAt, string window, bool overage) =>
        new { type = "rate_limit_event", rate_limit_info = new { status, rateLimitType = window, resetsAt = resetsAt.ToUnixTimeSeconds(), isUsingOverage = overage } };

    private static string Emit(object payload) => JsonSerializer.Serialize(new { emit = payload });
}
