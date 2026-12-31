using System.Text.Json.Nodes;

namespace FloorZero.ClaudeExperiments;

internal static class RecordingFields
{
    public const string Time = "2030-01-01T00:00:00.000Z";
    public const long EpochSeconds = 1893456000;

    public static readonly HashSet<string> Emptied =
        ["tools", "skills", "plugins", "slash_commands", "terminal_slash_commands", "agents", "mcp_servers"];

    public static readonly HashSet<string> Dropped =
    [
        "messaging_socket_path", "powershell_path", "credential_expires_at", "usageScopes", "overageStatus", "overageDisabledReason",
        "wire_tool_inputs", "backgroundOutputPath",
    ];

    public static readonly HashSet<string> Blanked = ["signature", "partial_json"];

    private static readonly HashSet<string> KnownFrames = Words("""
        assistant command_lifecycle control_response rate_limit_event result/error_during_execution result/success stream_event user
        system/background_tasks_changed system/init system/status system/task_notification system/task_started system/task_updated
        system/thinking_tokens
        """);

    private static readonly HashSet<string> KnownKeys = Words("""
        additional_directories agents analytics_disabled apiKeySource api_error_status api_message_id applied_edits background
        backgroundTaskId begun_message_ids budget by_type cacheCreationEphemeral1hInputTokens cacheCreationEphemeral5mInputTokens
        cacheCreationInputTokens cacheReadInputTokens cache_creation cache_creation_input_tokens cache_read_input_tokens call_ended caller
        canonicalModel capabilities claude-haiku-5-5 claude_code_version command command_uuid completed concurrency_limit container
        content content_block contextWindow context_management costBasis costUSD cwd decision delta depth_limit description diagnostics
        duration_api_ms duration_ms end_time ephemeral_1h_input_tokens ephemeral_5m_input_tokens errors estimated_tokens
        estimated_tokens_delta event failed fallback_credit fast_mode_disabled_reason fast_mode_state file filePath file_path
        first_content_frame_ms first_request_cache_read_input_tokens first_request_input_tokens five_hour foreground hook_framing id idle
        index inference_geo input inputTokens input_tokens input_transformations interrupted isImage isReplay isUsingOverage
        is_backgrounded is_error iterations killed kind lead maxOutputTokens max_depth may_change mcp_servers message model modelUsage
        model_usage_since_last_result name noOutputExpected non_execution_kind not_refused numLines num_turns origin original_cwd
        outputTokens output_file output_style output_tokens output_tokens_details owed_rows parent parent_tool_use_id partial_json patch
        per_turn_effort_active permissionMode permission_decision permission_denials plugins producer product_feedback_disabled provider
        queued_turn_count rateLimitType rate_limit_info read_only reason_type refused refused_by request_id request_sent_wall_ms requested
        resetsAt response result result_index role runId run_id run_in_background safety_stops sandbox_enabled sent served_by_anthropic
        server_tool_use service_tier session_id seven_day signature skills slash_commands source spawned spawned_by_subagents speed
        startLine start_time started_in_background state status stderr stdout still_queued stop_details stop_reason stop_sequence
        subagent_stats subtype summary system task_id task_type tasks terminal_reason terminal_slash_commands text thinking thinkingTokens
        thinking_display thinking_duration_ms thinking_tokens time_to_request_ms timeout timestamp tool_calls tool_input tool_name
        tool_result_meta tool_use_id tool_use_result tools totalLines total_cost_usd ttft_ms ttft_stream_ms type ultrathink_available
        ultrathink_typed_raises unifiedWindows unset usage user user_message_uuid user_message_uuids utilization uuid view_mode
        webSearchRequests web_fetch_requests web_search_requests written_at
        """);

    public static bool IsKnownKey(string key) => KnownKeys.Contains(key) || RecordingIds.IsFixed(key);

    public static bool IsKnownFrame(JsonNode frame)
    {
        var type = (string?)frame["type"] ?? "";
        return KnownFrames.Contains((string?)frame["subtype"] is { } subtype ? $"{type}/{subtype}" : type);
    }

    public static JsonNode? FixedValue(string key) => key switch
    {
        "timestamp" or "written_at" => Time,
        "resetsAt" => EpochSeconds,
        "start_time" or "end_time" or "request_sent_wall_ms" => EpochSeconds * 1000,
        "utilization" => 0.25,
        _ => null,
    };

    public static bool HoldsId(string key) =>
        key is "id" or "uuid" || key.EndsWith("_id") || key.EndsWith("Id") || key.EndsWith("_ids") || key.EndsWith("_uuid") || key.EndsWith("_uuids")
        || key is "still_queued" or "cancelled";

    private static HashSet<string> Words(string text) => [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];
}
