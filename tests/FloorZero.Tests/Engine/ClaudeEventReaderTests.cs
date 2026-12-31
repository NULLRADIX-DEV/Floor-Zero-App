using System.Globalization;
using FloorZero.Core.Events;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeEventReaderTests
{
    [Fact]
    public void Every_recorded_line_is_read()
    {
        Assert.NotEmpty(Directory.GetFiles(Recordings, "*.jsonl"));

        foreach (var file in Directory.GetFiles(Recordings, "*.jsonl", SearchOption.AllDirectories))
        {
            foreach (var line in File.ReadLines(file))
            {
                Assert.DoesNotContain(ClaudeEventReader.Read(line), item => item is BrokenLine);
            }
        }
    }

    [Fact]
    public void Init_gives_session_started_with_capabilities()
    {
        var line = DocumentedLine("system.jsonl", 0);

        var started = Assert.IsType<SessionStarted>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal("session-1", started.SessionId);
        Assert.Equal("haiku", started.Model);
        Assert.Equal("2.1.349", started.Version);
    }

    [Fact]
    public void Assistant_message_with_text_and_tool_use_gives_two_events()
    {
        var events = ClaudeEventReader.Read(DocumentedLine("assistant.jsonl", 0));

        Assert.Equal(2, events.Count);
        Assert.Equal("I will read the file.", Assert.IsType<AssistantText>(events[0]).Text);
        var call = Assert.IsType<ToolCalled>(events[1]);
        Assert.Equal("toolu-1", call.ToolUseId);
        Assert.Equal("Read", call.Tool);
        Assert.Equal("/work/office/notes.txt", call.Input.GetProperty("file_path").GetString());
        Assert.False(call.FromSubagent);
    }

    [Fact]
    public void Tool_use_with_parent_id_is_from_subagent()
    {
        var call = Assert.IsType<ToolCalled>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("assistant.jsonl", 1))));

        Assert.True(call.FromSubagent);
    }

    [Fact]
    public void Thinking_only_message_gives_nothing()
    {
        Assert.Empty(ClaudeEventReader.Read(DocumentedLine("assistant.jsonl", 2)));
    }

    [Fact]
    public void Tool_result_gives_finished_event_with_joined_text()
    {
        var plain = Assert.IsType<ToolFinished>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("user.jsonl", 0))));
        var failed = Assert.IsType<ToolFinished>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("user.jsonl", 1))));

        Assert.Equal(new ToolFinished("toolu-1", false, "file contents"), plain);
        Assert.Equal(new ToolFinished("toolu-2", true, "first line\nsecond line"), failed);
    }

    [Fact]
    public void Replayed_user_message_is_accepted_by_its_uuid()
    {
        var accepted = Assert.IsType<MessageAccepted>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("user.jsonl", 2))));

        Assert.Equal("msg-sent-1", accepted.MessageId);
    }

    [Fact]
    public void Text_delta_gives_text()
    {
        var delta = Assert.IsType<TextDelta>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("stream.jsonl", 1))));

        Assert.Equal("Hel", delta.Text);
    }

    [Fact]
    public void Other_stream_events_give_unknown_event()
    {
        var unknown = Assert.IsType<UnknownEvent>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("stream.jsonl", 0))));

        Assert.Equal("stream_event", unknown.Type);
    }

    [Fact]
    public void Result_success_gives_turn_ended_with_cost()
    {
        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("result.jsonl", 0))));

        Assert.Equal(new TurnEnded("session-1", false, "Done.", 0.0123m, "completed", null), ended);
    }

    [Fact]
    public void Result_error_keeps_api_status()
    {
        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("result.jsonl", 1))));

        Assert.True(ended.IsError);
        Assert.Equal(401, ended.ApiErrorStatus);
        Assert.Equal("Not logged in", ended.Result);
    }

    [Fact]
    public void Result_error_subtype_uses_errors_as_result()
    {
        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("result.jsonl", 2))));

        Assert.True(ended.IsError);
        Assert.Equal("Budget exceeded", ended.Result);
        Assert.Equal("budget_exhausted", ended.TerminalReason);
    }

    [Fact]
    public void Result_without_error_flag_counts_as_error()
    {
        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read("""{"type":"result","subtype":"success","result":"x"}""")));

        Assert.True(ended.IsError);
    }

    [Fact]
    public void Rate_limit_rejected_keeps_reset_time()
    {
        var limit = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("rate-limit.jsonl", 2))));

        Assert.Equal("rejected", limit.Status);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1798700000), limit.ResetsAt);
        Assert.Equal("five_hour", limit.Window);
        Assert.Null(limit.Utilization);
    }

    [Theory]
    [InlineData("0.42", 0.42)]
    [InlineData("1", 1.0)]
    [InlineData("1.05", 1.0)]
    [InlineData("55", 1.0)]
    [InlineData("0", 0.0)]
    [InlineData("-3", 0.0)]
    public void Utilization_is_always_between_zero_and_one(string raw, double expected)
    {
        var line = RateLimitLine($"\"utilization\":{raw}");

        var limit = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal(expected, limit.Utilization!.Value, 10);
    }

    [Fact]
    public void Reset_time_is_read_as_unix_seconds()
    {
        var line = RateLimitLine("\"resetsAt\":1798700000");

        var limit = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1798700000), limit.ResetsAt);
    }

    [Theory]
    [InlineData("1e300")]
    [InlineData("-5")]
    [InlineData("0")]
    [InlineData("1798700000000")]
    public void Out_of_range_reset_time_gives_null(string raw)
    {
        var line = RateLimitLine($"\"resetsAt\":{raw}");

        var limit = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Null(limit.ResetsAt);
    }

    [Fact]
    public void Control_response_gives_answer_with_success_flag()
    {
        var accepted = Assert.IsType<ControlAnswered>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("control.jsonl", 0))));
        var refused = Assert.IsType<ControlAnswered>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("control.jsonl", 1))));

        Assert.Equal(new ControlAnswered("req-1", true), accepted);
        Assert.Equal(new ControlAnswered("req-2", false), refused);
    }

    [Theory]
    [InlineData("""{"type":"system","subtype":"status"}""", "system/status")]
    [InlineData("""{"type":"future_type"}""", "future_type")]
    [InlineData("""{"foo":1}""", "")]
    [InlineData("[1,2]", "")]
    [InlineData("42", "")]
    [InlineData("\"text\"", "")]
    [InlineData("null", "")]
    public void Unknown_type_gives_unknown_event(string line, string expectedType)
    {
        var unknown = Assert.IsType<UnknownEvent>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal(expectedType, unknown.Type);
    }

    [Theory]
    [InlineData("""{"type":"assistant"}""", "assistant")]
    [InlineData("""{"type":"user","message":{"content":"plain"}}""", "user")]
    [InlineData("""{"type":"rate_limit_event"}""", "rate_limit_event")]
    [InlineData("""{"type":"control_response"}""", "control_response")]
    public void Known_type_with_wrong_shape_gives_unknown_event(string line, string expectedType)
    {
        var unknown = Assert.IsType<UnknownEvent>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal(expectedType, unknown.Type);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("""{"type":"result""")]
    [InlineData("plain text")]
    public void Invalid_json_gives_broken_line(string line)
    {
        Assert.IsType<BrokenLine>(Assert.Single(ClaudeEventReader.Read(line)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Empty_line_gives_nothing(string line)
    {
        Assert.Empty(ClaudeEventReader.Read(line));
    }

    [Fact]
    public void Deeply_nested_line_does_not_throw()
    {
        var line = new string('[', 5000) + new string(']', 5000);

        Assert.IsType<BrokenLine>(Assert.Single(ClaudeEventReader.Read(line)));
    }

    [Fact]
    public void Login_failure_gives_text_and_account_unusable()
    {
        var events = ClaudeEventReader.Read(DocumentedLine("assistant.jsonl", 3));

        Assert.Equal([new AssistantText("Not logged in"), new AccountUnusable("authentication_failed")], events);
    }

    [Theory]
    [InlineData("authentication_failed")]
    [InlineData("oauth_org_not_allowed")]
    [InlineData("account_on_hold")]
    [InlineData("verification_required")]
    [InlineData("billing_error")]
    public void Account_errors_give_account_unusable(string error)
    {
        var line = """{"type":"assistant","error":"ERROR","message":{"content":[{"type":"text","text":"t"}]}}""".Replace("ERROR", error);

        var events = ClaudeEventReader.Read(line);

        Assert.Equal([new AssistantText("t"), new AccountUnusable(error)], events);
    }

    [Fact]
    public void Account_error_without_message_still_gives_account_unusable()
    {
        var events = ClaudeEventReader.Read("""{"type":"assistant","error":"billing_error"}""");

        Assert.Equal([new AccountUnusable("billing_error")], events);
    }

    [Theory]
    [InlineData("rate_limit")]
    [InlineData("overloaded")]
    [InlineData("unknown")]
    public void Other_assistant_errors_give_only_the_text(string error)
    {
        var line = """{"type":"assistant","error":"ERROR","message":{"content":[{"type":"text","text":"t"}]}}""".Replace("ERROR", error);

        Assert.Equal([new AssistantText("t")], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("\"isUsingOverage\":true", true)]
    [InlineData("\"overageInUse\":true", true)]
    [InlineData("\"isUsingOverage\":false,\"overageInUse\":true", true)]
    [InlineData("\"isUsingOverage\":false,\"overageInUse\":false", false)]
    [InlineData("\"overageEnabled\":true,\"overageStatus\":\"allowed\"", false)]
    public void Overage_is_used_when_either_flag_is_true(string fields, bool expected)
    {
        var limit = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(RateLimitLine(fields))));

        Assert.Equal(expected, limit.UsesOverage);
    }

    [Fact]
    public void Account_billed_by_usage_uses_overage()
    {
        var limit = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("rate-limit.jsonl", 4))));

        Assert.Equal("allowed", limit.Status);
        Assert.Equal("overage", limit.Window);
        Assert.True(limit.UsesOverage);
    }

    [Fact]
    public void Overage_flag_is_read_from_rate_limit_info()
    {
        var overage = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("rate-limit.jsonl", 3))));
        var plain = Assert.IsType<LimitReported>(Assert.Single(ClaudeEventReader.Read(DocumentedLine("rate-limit.jsonl", 0))));

        Assert.True(overage.UsesOverage);
        Assert.Equal("overage", overage.Window);
        Assert.False(plain.UsesOverage);
    }

    [Theory]
    [InlineData("""{"type":"result","is_error":false,"result":"a\ud83db"}""", "a\uFFFDb")]
    [InlineData("""{"type":"result","is_error":false,"result":"a\ude00b"}""", "a\uFFFDb")]
    [InlineData("""{"type":"result","is_error":false,"result":"a\ud83d"}""", "a\uFFFD")]
    [InlineData("""{"type":"result","is_error":false,"result":"\ud83d\ude00"}""", "\ud83d\ude00")]
    [InlineData("""{"type":"result","is_error":false,"result":"\\ud83d"}""", "\\ud83d")]
    [InlineData("""{"type":"result","is_error":true,"errors":["x\ud83d"]}""", "x\uFFFD")]
    public void Lone_surrogate_escape_keeps_the_result_event(string line, string expectedResult)
    {
        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal(expectedResult, ended.Result);
    }

    [Fact]
    public void Raw_lone_surrogate_char_keeps_the_result_event()
    {
        var line = "{\"type\":\"result\",\"is_error\":false,\"result\":\"a" + '\ud83d' + "b\"}";

        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal("a\uFFFDb", ended.Result);
    }

    [Fact]
    public void Lone_surrogate_in_tool_result_keeps_the_tool_finished_event()
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","tool_use_id":"t1","content":"o\ud83dk"}]}}""";

        var finished = Assert.IsType<ToolFinished>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal("o\uFFFDk", finished.Output);
    }

    [Fact]
    public void Deeply_nested_tool_input_keeps_the_message()
    {
        var input = new string('[', 100) + new string(']', 100);
        var line = """{"type":"assistant","message":{"content":[{"type":"tool_use","id":"t1","name":"Edit","input":""" + input + "}]}}";

        var call = Assert.IsType<ToolCalled>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal("Edit", call.Tool);
    }

    [Fact]
    public void Each_window_is_reported()
    {
        var line = File.ReadLines(Path.Combine(Recordings, "turn.jsonl")).Single(text => text.Contains("\"rate_limit_event\""));

        var reset = DateTimeOffset.FromUnixTimeSeconds(1893456000);
        Assert.Equal(
            [
                new LimitReported("allowed", reset, 0.25, "five_hour"),
                new LimitReported("allowed", reset, 0.25, "seven_day"),
            ],
            Limits(line));
    }

    [Theory]
    [InlineData(200, 100)]
    [InlineData(100, 200)]
    public void Rejected_at_the_top_counts_for_its_window(int top, int window)
    {
        var line = WindowsLine(
            $"\"status\":\"rejected\",\"rateLimitType\":\"seven_day\",\"resetsAt\":{top}",
            $$"""
            "five_hour":{"status":"allowed","resetsAt":50,"utilization":0.1},"seven_day":{"status":"allowed","resetsAt":{{window}},"utilization":1}
            """);

        Assert.Equal(
            [
                new LimitReported("allowed", At(50), 0.1, "five_hour"),
                new LimitReported("rejected", At(200), 1, "seven_day"),
            ],
            Limits(line));
    }

    [Fact]
    public void Rejected_window_counts_without_the_top()
    {
        var line = WindowsLine(
            "\"status\":\"allowed\",\"rateLimitType\":\"five_hour\",\"resetsAt\":100",
            """
            "five_hour":{"status":"rejected","resetsAt":200},"seven_day":{"status":"rejected","resetsAt":300},"other":{"status":"allowed","utilization":7}
            """);

        Assert.Equal(
            [
                new LimitReported("rejected", At(200), null, "five_hour"),
                new LimitReported("rejected", At(300), null, "seven_day"),
                new LimitReported("allowed", null, 1, "other"),
            ],
            Limits(line));
    }

    [Fact]
    public void Named_window_missing_in_the_list_is_reported()
    {
        var line = WindowsLine(
            "\"status\":\"rejected\",\"rateLimitType\":\"overage\",\"resetsAt\":100",
            "\"five_hour\":{\"status\":\"allowed\"}");

        Assert.Equal(
            [
                new LimitReported("allowed", null, null, "five_hour"),
                new LimitReported("rejected", At(100), null, "overage"),
            ],
            Limits(line));
    }

    [Fact]
    public void Rejected_without_a_window_name_is_reported()
    {
        var line = WindowsLine("\"status\":\"rejected\"", "\"five_hour\":{\"status\":\"allowed\"}");

        Assert.Equal(
            [
                new LimitReported("allowed", null, null, "five_hour"),
                new LimitReported("rejected", null, null),
            ],
            Limits(line));
    }

    [Theory]
    [InlineData("isUsingOverage", "overage", "False,False,True")]
    [InlineData("overageInUse", "overage", "False,False,True")]
    [InlineData("isUsingOverage", "five_hour", "True,False")]
    [InlineData("overageInUse", "seven_day", "False,True")]
    public void Overage_belongs_to_the_top_event(string flag, string named, string expected)
    {
        var line = WindowsLine(
            $"\"{flag}\":true,\"errorCode\":\"credits_required\",\"rateLimitType\":\"{named}\",\"status\":\"allowed\"",
            "\"five_hour\":{},\"seven_day\":{}");

        var limits = Limits(line);

        Assert.Equal(expected, string.Join(',', limits.Select(limit => limit.UsesOverage)));
    }

    [Fact]
    public void Overage_without_a_window_name_is_reported()
    {
        var line = WindowsLine("\"isUsingOverage\":true,\"status\":\"allowed\",\"resetsAt\":100", "\"five_hour\":{\"status\":\"allowed\"}");

        Assert.Equal(
            [
                new LimitReported("allowed", null, null, "five_hour"),
                new LimitReported("allowed", At(100), null, null, true),
            ],
            Limits(line));
    }

    [Fact]
    public void Top_without_a_window_name_adds_no_event()
    {
        var line = WindowsLine("\"status\":\"allowed\",\"resetsAt\":100", "\"five_hour\":{\"status\":\"allowed\"}");

        Assert.Equal([new LimitReported("allowed", null, null, "five_hour")], Limits(line));
    }

    [Theory]
    [InlineData("rejected", 100, "{\"status\":\"allowed\"}", "rejected", 100, 0.5)]
    [InlineData("allowed", 200, "{\"status\":\"allowed\",\"resetsAt\":100}", "allowed", 100, 0.5)]
    [InlineData("allowed_warning", 100, "{}", "allowed_warning", 100, 0.5)]
    [InlineData("allowed", 200, "{\"status\":\"rejected\",\"resetsAt\":100,\"utilization\":1}", "rejected", 200, 1)]
    [InlineData("allowed", 200, "{\"status\":\"allowed\",\"resetsAt\":100}", "allowed", 200, 0.5, true)]
    public void Named_window_is_merged_with_the_top(
        string status, int reset, string window, string expectedStatus, int expectedReset, double expectedUtilization, bool overage = false)
    {
        var line = WindowsLine(
            $"\"status\":\"{status}\",\"resetsAt\":{reset},\"utilization\":0.5,\"rateLimitType\":\"five_hour\",\"isUsingOverage\":{(overage ? "true" : "false")}",
            "\"five_hour\":" + window);

        Assert.Equal([new LimitReported(expectedStatus, At(expectedReset), expectedUtilization, "five_hour", overage)], Limits(line));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("\"five_hour\"")]
    [InlineData("{\"five_hour\":1,\"seven_day\":null}")]
    [InlineData("{\"seven_day\":1,\"other\":\"x\"}")]
    public void Limit_without_windows_is_read_as_before(string windows)
    {
        var line = RateLimitLine($"\"rateLimitType\":\"five_hour\",\"utilization\":0.5,\"unifiedWindows\":{windows}");

        Assert.Equal([new LimitReported("allowed", null, 0.5, "five_hour")], Limits(line));
    }

    [Fact]
    public void Queued_message_is_reported()
    {
        var line = """{"type":"command_lifecycle","command_uuid":"msg-1","state":"queued","uuid":"other"}""";

        Assert.Equal([new MessageQueued("msg-1")], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("\"state\":\"started\"", "command_lifecycle/started")]
    [InlineData("\"state\":\"cancelled\"", "command_lifecycle/cancelled")]
    [InlineData("\"state\":1", "command_lifecycle")]
    public void Other_command_states_give_unknown_event(string field, string expectedType)
    {
        var line = """{"type":"command_lifecycle","command_uuid":"msg-1",""" + field + "}";

        Assert.Equal([new UnknownEvent(expectedType)], ClaudeEventReader.Read(line));
    }

    [Fact]
    public void Queued_comes_before_accepted_during_a_tool()
    {
        var events = Recorded("queued.jsonl").ToList();

        var queued = events.OfType<MessageQueued>().Last();
        var queuedAt = events.IndexOf(queued);
        var finishedAt = events.FindIndex(item => item is ToolFinished);
        var acceptedAt = events.IndexOf(new MessageAccepted(queued.MessageId));
        Assert.True(queuedAt < finishedAt && finishedAt < acceptedAt, $"{queuedAt}, {finishedAt}, {acceptedAt}");
    }

    [Theory]
    [InlineData("[]", 0)]
    [InlineData("""[{"task_id":"a"},{"task_id":"b"}]""", 2)]
    public void Background_tasks_are_counted(string tasks, int expected)
    {
        var line = """{"type":"system","subtype":"background_tasks_changed","tasks":""" + tasks + "}";

        Assert.Equal([new BackgroundTasksChanged(expected)], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"tasks\":null")]
    [InlineData(",\"tasks\":{}")]
    [InlineData(",\"tasks\":0")]
    public void Broken_background_tasks_are_not_zero(string field)
    {
        var line = """{"type":"system","subtype":"background_tasks_changed" """ + field + "}";

        Assert.IsType<BrokenLine>(Assert.Single(ClaudeEventReader.Read(line)));
    }

    [Fact]
    public void Aborted_turn_has_no_internal_text()
    {
        var events = Recorded("interrupt.jsonl");

        var aborted = events.OfType<TurnEnded>().Single(ended => ended.TerminalReason == "aborted_tools");

        Assert.Equal("", aborted.Result);
        Assert.True(aborted.IsError);
    }

    [Fact]
    public void Cost_of_each_turn_can_be_added()
    {
        var turns = Recorded("turn.jsonl").OfType<TurnEnded>().ToList();

        Assert.Equal([0.005395810000000001m, 0.00027293m], turns.Select(turn => turn.CostUsd));
        Assert.Equal(0.005668740000000001m, turns.Sum(turn => turn.CostUsd));
    }

    [Theory]
    [InlineData("", "0")]
    [InlineData(",\"total_cost_usd\":5", "0")]
    [InlineData(",\"model_usage_since_last_result\":null", "0")]
    [InlineData(",\"model_usage_since_last_result\":{\"a\":1,\"b\":{}}", "0")]
    [InlineData(",\"model_usage_since_last_result\":{\"a\":{\"costUSD\":0.25},\"b\":{\"costUSD\":0.5}}", "0.75")]
    [InlineData(",\"model_usage_since_last_result\":{\"a\":{\"costUSD\":-1},\"b\":{\"costUSD\":0.5}}", "0.5")]
    public void Cost_is_summed_over_the_models_of_the_turn(string field, string expected)
    {
        var line = """{"type":"result","is_error":false""" + field + "}";

        var ended = Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(line)));

        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), ended.CostUsd);
    }

    [Fact]
    public void Tool_allowed_by_a_hook_is_marked() =>
        Assert.Equal(ToolApproval.ByHook, Assert.Single(Recorded("turn.jsonl").OfType<ToolFinished>()).Approval);

    [Theory]
    [InlineData("")]
    [InlineData(",\"tool_result_meta\":null")]
    [InlineData(",\"tool_result_meta\":[1]")]
    [InlineData(",\"tool_result_meta\":[{\"id\":\"t1\"}]")]
    [InlineData(",\"tool_result_meta\":[{\"id\":\"t1\",\"permission_decision\":{\"decision\":\"reject\",\"source\":\"config\"}}]")]
    [InlineData(",\"tool_result_meta\":[{\"id\":\"t2\",\"permission_decision\":{\"decision\":\"accept\",\"source\":\"hook\"}}]")]
    public void Tool_nothing_accepted_is_marked_as_not_accepted(string field)
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","tool_use_id":"t1","content":"x"}]}""" + field + "}";

        Assert.Equal([new ToolFinished("t1", false, "x")], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("config", false)]
    [InlineData("config", true)]
    [InlineData("user", false)]
    public void Tool_accepted_by_something_else_than_a_hook_is_marked(string source, bool isError)
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","tool_use_id":"t1","content":"x","is_error":""" + (isError ? "true" : "false")
            + """}]},"tool_result_meta":[""" + Entry("t1", "accept", source) + "]}";

        Assert.Equal([new ToolFinished("t1", isError, "x", ToolApproval.ByOther)], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("hook", "config")]
    [InlineData("config", "hook")]
    public void One_acceptance_by_something_else_counts(string first, string second)
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","tool_use_id":"t1","content":"x"}]},"tool_result_meta":["""
            + Entry("t1", "accept", first) + "," + Entry("t1", "accept", second) + "]}";

        Assert.Equal([new ToolFinished("t1", false, "x", ToolApproval.ByOther)], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("denied.jsonl")]
    [InlineData("interrupt.jsonl")]
    public void Denied_or_stopped_tool_is_not_marked(string file) =>
        Assert.Equal(ToolApproval.NotAccepted, Assert.Single(Recorded(file).OfType<ToolFinished>()).Approval);

    [Fact]
    public void Recorded_refusal_is_marked() =>
        Assert.True(Assert.Single(Recorded("denied.jsonl").OfType<ToolFinished>()).Refused);

    // It may have run in part or in full
    [Fact]
    public void Stopped_call_is_not_marked_as_refused() =>
        Assert.False(Assert.Single(Recorded("interrupt.jsonl").OfType<ToolFinished>()).Refused);

    [Theory]
    [InlineData("\"refused_by\":\"hook\"", true)]
    [InlineData("\"permission_decision\":{\"decision\":\"reject\",\"source\":\"hook\"}", true)]
    [InlineData("\"permission_decision\":{\"decision\":\"accept\",\"source\":\"hook\"}", false)]
    [InlineData("\"other\":1", false)]
    public void Tool_that_did_not_run_is_marked(string entry, bool refused)
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","tool_use_id":"t1","content":"x","is_error":true}]},"tool_result_meta":[{"id":"t1",""" + entry + "}]}";

        Assert.Equal(refused, Assert.IsType<ToolFinished>(Assert.Single(ClaudeEventReader.Read(line))).Refused);
    }

    [Theory]
    [InlineData("aborted_tools")]
    [InlineData("aborted_streaming")]
    public void Interrupted_turn_has_no_text(string reason)
    {
        var line = """{"type":"result","is_error":true,"result":"x","errors":["y"],"terminal_reason":""" + "\"" + reason + "\"}";

        Assert.Equal("", Assert.IsType<TurnEnded>(Assert.Single(ClaudeEventReader.Read(line))).Result);
    }

    [Theory]
    [InlineData("accept", "reject")]
    [InlineData("reject", "accept")]
    public void Tool_with_contradicting_decisions_is_not_marked(string first, string second)
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","tool_use_id":"t1","content":"x"}]},"tool_result_meta":["""
            + HookEntry("\"id\":\"t1\",", first) + "," + HookEntry("\"id\":\"t1\",", second) + "]}";

        Assert.Equal([new ToolFinished("t1", false, "x")], ClaudeEventReader.Read(line));
    }

    [Theory]
    [InlineData("\"id\":\"\",")]
    [InlineData("")]
    public void Tool_result_without_an_id_is_not_marked(string id)
    {
        var line = """{"type":"user","message":{"content":[{"type":"tool_result","content":"x"}]},"tool_result_meta":["""
            + HookEntry(id, "accept") + "]}";

        Assert.Equal([new ToolFinished("", false, "x")], ClaudeEventReader.Read(line));
    }

    [Fact]
    public void Cost_too_large_to_add_is_a_broken_line()
    {
        var line = """{"type":"result","model_usage_since_last_result":{"a":{"costUSD":7.9e28},"b":{"costUSD":7.9e28}}}""";

        Assert.IsType<BrokenLine>(Assert.Single(ClaudeEventReader.Read(line)));
    }

    private static string HookEntry(string id, string decision) =>
        "{" + id + "\"permission_decision\":{\"decision\":\"" + decision + "\",\"source\":\"hook\"}}";

    private static string Entry(string id, string decision, string source) =>
        "{\"id\":\"" + id + "\",\"permission_decision\":{\"decision\":\"" + decision + "\",\"source\":\"" + source + "\"}}";

    private static IEnumerable<ClaudeEvent> Recorded(string file) =>
        File.ReadLines(Path.Combine(Recordings, file)).SelectMany(ClaudeEventReader.Read);

    private static string Recordings => Path.Combine(AppContext.BaseDirectory, "recordings");

    private static DateTimeOffset At(int seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds);

    private static IReadOnlyList<LimitReported> Limits(string line) => ClaudeEventReader.Read(line).Cast<LimitReported>().ToList();

    private static string WindowsLine(string top, string windows) =>
        """{"type":"rate_limit_event","rate_limit_info":{""" + top + ",\"unifiedWindows\":{" + windows + "}}}";

    private static string RateLimitLine(string field) =>
        """{"type":"rate_limit_event","rate_limit_info":{"status":"allowed",""" + field + "}}";

    private static string DocumentedLine(string file, int index) =>
        File.ReadLines(Path.Combine(Recordings, "documented", file)).ElementAt(index);
}
