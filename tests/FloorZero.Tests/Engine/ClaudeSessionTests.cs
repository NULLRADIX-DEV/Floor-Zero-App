using System.Diagnostics;
using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeSessionTests : IAsyncDisposable
{
    private const string Init = """{"emit":{"type":"system","subtype":"init","session_id":"s-1","model":"haiku"}}""";
    private const string Answer = """{"emit":{"type":"assistant","message":{"content":[{"type":"text","text":"hello"}]}}}""";
    private const string Result = """{"emit":{"type":"result","session_id":"s-1","is_error":false,"result":"done","total_cost_usd":0.01}}""";
    private const string WaitInput = """{"waitInput":true}""";
    private const string SecretKey = "sk-test-secret-value";

    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);

    private readonly FakeClaudeRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task Normal_turn_yields_events_and_stays_open()
    {
        var session = await _run.StartAsync(Init, Answer, Result, WaitInput);

        var events = await FakeClaudeRun.ReadUntilAsync<TurnEnded>(session);

        Assert.IsType<SessionStarted>(events[0]);
        Assert.Equal("hello", Assert.IsType<AssistantText>(events[1]).Text);
        Assert.False(Assert.IsType<TurnEnded>(events[2]).IsError);
        Assert.Equal("s-1", session.SessionId);
        Assert.False(session.Exited.IsCompleted);
    }

    [Fact]
    public async Task Secrets_of_the_session_are_removed_from_the_output_and_numbers_stay()
    {
        var token = new string('f', 64);
        var launch = _run.Launch();
        launch = launch with
        {
            Environment = new Dictionary<string, string>(launch.Environment) { ["FLOORZERO_GUARD_TOKEN"] = token, ["MAX_OUTPUT_TOKENS"] = "32000" },
        };
        _run.WriteScript(FakeClaudeScript.ToolResult($"FLOORZERO_GUARD_TOKEN={token}"), FakeClaudeScript.ResultWithStatus("done", 32000));
        var session = await _run.StartAsync(launch);

        var events = await FakeClaudeRun.ReadAllAsync(session);

        Assert.Equal("FLOORZERO_GUARD_TOKEN=[entfernt]", Assert.Single(events.OfType<ToolFinished>()).Output);
        Assert.Equal(32000, Assert.Single(events.OfType<TurnEnded>()).ApiErrorStatus);
    }

    [Fact]
    public async Task Result_of_a_tool_names_the_tool()
    {
        _run.WriteScript(FakeClaudeScript.ToolUse("Bash", new { command = "ls" }), FakeClaudeScript.ToolResult("done"), FakeClaudeScript.Result("ok"));
        var session = await _run.StartAsync(_run.Launch());

        var events = await FakeClaudeRun.ReadAllAsync(session);

        Assert.Equal("Bash", Assert.Single(events.OfType<ToolFinished>()).Tool);
    }

    [Fact]
    public async Task Second_message_reaches_same_process()
    {
        var session = await _run.StartAsync(WaitInput, WaitInput, WaitInput);

        var first = await session.SendAsync("one", TestContext.Current.CancellationToken);
        var second = await session.SendAsync("two", TestContext.Current.CancellationToken);

        var log = await FakeClaudeLog.WaitForAsync(_run.LogPath, entries => entries.Count(entry => entry.HasKind("input")) == 2, TestContext.Current.CancellationToken);
        Assert.Single(log, entry => entry.HasKind("start"));
        var sent = log.Where(entry => entry.HasKind("input")).Select(entry => JsonDocument.Parse(entry.GetProperty("line").GetString()!).RootElement).ToList();
        Assert.Equal([first, second], sent.Select(message => message.GetProperty("uuid").GetString()));
        Assert.Equal(["one", "two"], sent.Select(message => message.GetProperty("message").GetProperty("content").GetString()));
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task Interrupt_answered_returns_true()
    {
        var session = await _run.StartAsync("""{"answerInterrupt":true}""", WaitInput);

        Assert.True(await session.InterruptAsync(Long, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Interrupt_ignored_returns_false_after_timeout()
    {
        var session = await _run.StartAsync(WaitInput, WaitInput);

        var watch = Stopwatch.StartNew();
        var answered = await session.InterruptAsync(Short, TestContext.Current.CancellationToken);

        Assert.False(answered);
        Assert.True(watch.Elapsed >= Short - TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public async Task Crash_completes_events_with_exit_code_and_stderr()
    {
        var session = await _run.StartAsync(Init, """{"stderr":"boom happened"}""", """{"exit":7}""");

        var events = await FakeClaudeRun.ReadAllAsync(session);

        Assert.IsType<SessionStarted>(Assert.Single(events));
        Assert.Equal(7, await session.Exited.WaitAsync(Long, TestContext.Current.CancellationToken));
        Assert.Contains("boom happened", session.ErrorOutput);
    }

    [Fact]
    public async Task Broken_line_does_not_end_session()
    {
        var session = await _run.StartAsync("""{"raw":"{broken\n"}""", Result, WaitInput);

        var events = await FakeClaudeRun.ReadUntilAsync<TurnEnded>(session);

        Assert.IsType<BrokenLine>(events[0]);
        Assert.IsType<TurnEnded>(events[1]);
        Assert.False(session.Exited.IsCompleted);
    }

    [Fact]
    public async Task Stop_ends_process_and_children()
    {
        var session = await _run.StartAsync("""{"spawnChild":true}""", """{"sleepMs":60000}""");
        var cancellation = TestContext.Current.CancellationToken;
        using var child = await _run.WaitForChildAsync();

        await session.StopAsync(Short);

        await session.Exited.WaitAsync(Long, cancellation);
        await child.WaitForExitAsync(cancellation).WaitAsync(Long, cancellation);
        Assert.True(child.HasExited);
    }

    [Fact]
    public async Task Stop_closes_input_first_and_allows_repeated_and_parallel_calls()
    {
        var session = await _run.StartAsync(WaitInput);

        await Task.WhenAll(session.StopAsync(Long), session.StopAsync(Long));
        await session.StopAsync(Long);
        await session.DisposeAsync();
        await session.DisposeAsync();

        Assert.Equal(3, await session.Exited);
    }

    [Fact]
    public async Task Sets_fixed_environment_and_arguments()
    {
        File.WriteAllText(Path.Combine(_run.Folder, "role.md"), "role");
        File.WriteAllText(Path.Combine(_run.Folder, "mcp.json"), "{}");
        var configDirectory = Path.Combine(_run.Folder, "config");
        var launch = _run.Launch() with { Model = "sonnet" };
        launch = launch with
        {
            ConfigDirectory = configDirectory,
            ResumeFrom = "abc-123",
            RolePromptFile = Path.Combine(_run.Folder, "role.md"),
            McpConfigFile = Path.Combine(_run.Folder, "mcp.json"),
            MaxBudgetUsd = 5m,
            ApiKey = SecretKey,
        };
        _run.WriteScript();

        await _run.StartAsync(launch);

        var start = await _run.StartEntryAsync();
        var arguments = await _run.ArgumentsAsync();
        Assert.Equal(
            [
                "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--include-partial-messages",
                "--replay-user-messages", "--permission-mode", "manual", "--permission-prompts", "none",
                .. OperatingSystem.IsWindows() ? Array.Empty<string>() : ["--disallowedTools", "PowerShell"],
                "--setting-sources", "project", "--strict-mcp-config",
                "--model", "sonnet",
                "--resume", "abc-123",
                "--append-system-prompt-file", Path.Combine(_run.Folder, "role.md"),
                "--mcp-config", Path.Combine(_run.Folder, "mcp.json"),
                "--settings", GuardSettings.Create(GuardProgram.Path),
                "--max-budget-usd", "5",
            ],
            arguments);
        var environment = start.GetProperty("env");
        Assert.Equal("1", environment.GetProperty("CLAUDE_CODE_DISABLE_AUTO_MEMORY").GetString());
        Assert.Equal("1", environment.GetProperty("DISABLE_AUTOUPDATER").GetString());
        Assert.Equal(configDirectory, environment.GetProperty("CLAUDE_CONFIG_DIR").GetString());
        Assert.True(start.GetProperty("hasApiKey").GetBoolean());
        Assert.DoesNotContain(SecretKey, string.Join('\n', FakeClaudeLog.Read(_run.LogPath)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData(null)]
    public void Powershell_tool_is_on_only_on_windows(string? wish)
    {
        var launch = _run.Launch();
        if (wish is not null)
            launch = launch with { Environment = new Dictionary<string, string>(launch.Environment) { ["CLAUDE_CODE_USE_POWERSHELL_TOOL"] = wish } };

        var info = ClaudeStartInfo.Create(launch);

        Assert.Equal(!OperatingSystem.IsWindows(), info.ArgumentList.Contains("--disallowedTools"));
        if (OperatingSystem.IsWindows()) Assert.Equal("1", info.Environment["CLAUDE_CODE_USE_POWERSHELL_TOOL"]);
    }

    [Fact]
    public async Task Build_servers_are_not_shared_unless_the_launch_says_so()
    {
        _run.WriteScript();

        await _run.StartAsync();

        var environment = (await _run.StartEntryAsync()).GetProperty("env");
        Assert.Equal("1", environment.GetProperty("MSBUILDDISABLENODEREUSE").GetString());
        Assert.Equal("false", environment.GetProperty("UseSharedCompilation").GetString());
    }

    [Fact]
    public async Task Build_server_variables_named_by_the_launch_win()
    {
        _run.WriteScript();
        var launch = _run.Launch();

        await _run.StartAsync(launch with { Environment = new Dictionary<string, string>(launch.Environment) { ["MSBUILDDISABLENODEREUSE"] = "0", ["UseSharedCompilation"] = "true" } });

        var environment = (await _run.StartEntryAsync()).GetProperty("env");
        Assert.Equal("0", environment.GetProperty("MSBUILDDISABLENODEREUSE").GetString());
        Assert.Equal("true", environment.GetProperty("UseSharedCompilation").GetString());
    }

    [Fact]
    public async Task Without_optional_values_only_the_fixed_arguments_and_model_are_passed()
    {
        _run.WriteScript();

        await _run.StartAsync();

        var start = await _run.StartEntryAsync();
        var arguments = await _run.ArgumentsAsync();
        Assert.Equal(OperatingSystem.IsWindows() ? 19 : 21, arguments.Count);
        Assert.Equal(["--model", "haiku", "--settings", GuardSettings.Create(GuardProgram.Path)], arguments.TakeLast(4));
        Assert.False(start.GetProperty("hasApiKey").GetBoolean());
        Assert.Equal(JsonValueKind.Null, start.GetProperty("env").GetProperty("CLAUDE_CONFIG_DIR").ValueKind);
    }

    [Fact]
    public async Task Resume_path_with_spaces_is_one_argument()
    {
        var path = Path.Combine(_run.Folder, "my folder", "t 1.jsonl");
        _run.WriteScript();

        await _run.StartAsync(_run.Launch() with { ResumeFrom = path });

        var arguments = await _run.ArgumentsAsync();
        Assert.Equal(path, arguments[arguments.IndexOf("--resume") + 1]);
    }

    [Fact]
    public async Task Send_after_exit_throws_invalid_operation()
    {
        var session = await _run.StartAsync("""{"exit":0}""");
        await session.Exited.WaitAsync(Long, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SendAsync("late", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Interrupt_after_exit_returns_false()
    {
        var session = await _run.StartAsync("""{"exit":0}""");
        await session.Exited.WaitAsync(Long, TestContext.Current.CancellationToken);

        Assert.False(await session.InterruptAsync(Short, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Umlauts_and_emoji_survive_both_directions()
    {
        const string text = "Grüße aus Köln 😀 ÄÖÜ ß";
        var session = await _run.StartAsync(
            JsonSerializer.Serialize(new { emit = new { type = "assistant", message = new { content = new[] { new { type = "text", text } } } } }, RawUtf8),
            WaitInput);

        var events = await FakeClaudeRun.ReadUntilAsync<AssistantText>(session);
        await session.SendAsync(text, TestContext.Current.CancellationToken);

        Assert.Equal(text, Assert.IsType<AssistantText>(events[^1]).Text);
        var log = await FakeClaudeLog.WaitForAsync(_run.LogPath, entries => entries.Any(entry => entry.HasKind("input")), TestContext.Current.CancellationToken);
        var line = log.Single(entry => entry.HasKind("input")).GetProperty("line").GetString()!;
        Assert.Equal(text, JsonDocument.Parse(line).RootElement.GetProperty("message").GetProperty("content").GetString());
    }

    [Fact]
    public async Task Line_of_two_megabytes_is_read()
    {
        var text = new string('x', 2 * 1024 * 1024);
        var session = await _run.StartAsync(
            JsonSerializer.Serialize(new { emit = new { type = "assistant", message = new { content = new[] { new { type = "text", text } } } } }, RawUtf8),
            WaitInput);

        var events = await FakeClaudeRun.ReadUntilAsync<AssistantText>(session);

        Assert.Equal(text.Length, Assert.IsType<AssistantText>(events[^1]).Text.Length);
    }

    [Fact]
    public async Task Host_kill_ends_claude_and_children()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Job objects exist only on Windows");
        _run.WriteScript("""{"spawnChild":true}""", """{"sleepMs":60000}""");
        var cancellation = TestContext.Current.CancellationToken;
        var helperInfo = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "FloorZero.SessionHost.exe"), FakeClaude.Path)
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        helperInfo.Environment["FAKE_CLAUDE_LOG"] = _run.LogPath;
        helperInfo.Environment["FAKE_CLAUDE_SCRIPT"] = _run.ScriptPath;
        using var helper = Process.Start(helperInfo)!;
        var entries = await FakeClaudeLog.WaitForAsync(_run.LogPath, log => log.Any(entry => entry.HasKind("child")), cancellation);
        using var claude = Process.GetProcessById(entries.Single(entry => entry.HasKind("start")).GetProperty("pid").GetInt32());
        using var child = Process.GetProcessById(entries.Single(entry => entry.HasKind("child")).GetProperty("pid").GetInt32());

        helper.Kill();

        await Task.WhenAll(claude.WaitForExitAsync(cancellation), child.WaitForExitAsync(cancellation)).WaitAsync(TimeSpan.FromSeconds(5), cancellation);
        Assert.True(claude.HasExited);
        Assert.True(child.HasExited);
    }

    [Theory]
    [InlineData("ANTHROPIC_API_KEY")]
    [InlineData("anthropic_api_key")]
    public async Task Api_key_in_environment_is_refused(string name)
    {
        var launch = _run.Launch() with { Environment = new Dictionary<string, string> { [name] = SecretKey } };

        await AssertRefusedWithoutProcessAsync<ArgumentException>(launch);
    }

    [Theory]
    [InlineData("")]
    [InlineData("guard")]
    public async Task Launch_without_guard_is_refused(string guard) =>
        await AssertRefusedWithoutProcessAsync<ArgumentException>(_run.Launch() with { GuardProgram = guard });

    [Fact]
    public async Task User_settings_are_not_loaded()
    {
        _run.WriteScript();

        await _run.StartAsync();

        var arguments = await _run.ArgumentsAsync();
        Assert.Equal("project", arguments[arguments.IndexOf("--setting-sources") + 1]);
        Assert.Contains("--strict-mcp-config", arguments);
    }

    [Theory]
    [InlineData("--permission-mode", "manual")]
    [InlineData("--permission-prompts", "none")]
    public void Calls_nobody_answers_are_denied_by_the_arguments(string option, string value)
    {
        var arguments = ClaudeStartInfo.Create(_run.Launch()).ArgumentList.ToList();

        Assert.Equal(value, arguments[arguments.IndexOf(option) + 1]);
    }

    [Fact]
    public void Launch_text_hides_the_api_key()
    {
        var launch = _run.Launch() with { ApiKey = SecretKey };

        Assert.DoesNotContain(SecretKey, launch.ToString());
    }

    [Fact]
    public async Task Error_output_hides_the_api_key()
    {
        _run.WriteScript($$"""{"stderr":"key {{SecretKey}} rejected"}""", """{"exit":1}""");
        var session = await _run.StartAsync(_run.Launch() with { ApiKey = SecretKey });

        await session.Exited.WaitAsync(Long, TestContext.Current.CancellationToken);

        Assert.Contains("rejected", session.ErrorOutput);
        Assert.DoesNotContain(SecretKey, session.ErrorOutput);
    }

    [Fact]
    public async Task Error_output_hides_secret_looking_environment_values()
    {
        _run.WriteScript("""{"stderr":"login tok-123 and pass-456 and plain-789"}""", """{"exit":1}""");
        var launch = _run.Launch() with { Environment = _run.Launch().Environment.Concat(new Dictionary<string, string> { ["MY_TOKEN"] = "tok-123", ["db_password"] = "pass-456", ["PLAIN"] = "plain-789" }).ToDictionary() };
        var session = await _run.StartAsync(launch);

        await session.Exited.WaitAsync(Long, TestContext.Current.CancellationToken);

        Assert.DoesNotContain("tok-123", session.ErrorOutput);
        Assert.DoesNotContain("pass-456", session.ErrorOutput);
        Assert.Contains("plain-789", session.ErrorOutput);
    }

    [Fact]
    public async Task Last_line_without_line_break_is_delivered_at_exit()
    {
        var session = await _run.StartAsync("""{"raw":"{\"type\":\"result\",\"session_id\":\"s-1\",\"is_error\":false,\"result\":\"done\"}"}""", """{"exit":0}""");

        var events = await FakeClaudeRun.ReadAllAsync(session);

        Assert.IsType<TurnEnded>(Assert.Single(events));
    }

    [Fact]
    public async Task Error_output_keeps_only_the_last_8_kilobytes()
    {
        var lines = Enumerable.Range(0, 400).Select(index => $$"""{"stderr":"line {{index:D3}} {{new string('e', 100)}}"}""").Append("""{"exit":1}""");
        _run.WriteScript(lines.ToArray());
        var session = await _run.StartAsync();

        await session.Exited.WaitAsync(Long, TestContext.Current.CancellationToken);

        Assert.InRange(session.ErrorOutput.Length, 8000, 8192);
        Assert.Contains("line 399", session.ErrorOutput);
        Assert.DoesNotContain("line 000", session.ErrorOutput);
    }

    private static readonly JsonSerializerOptions RawUtf8 = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private async Task AssertRefusedWithoutProcessAsync<TException>(ClaudeLaunch launch) where TException : Exception
    {
        _run.WriteScript();

        await Assert.ThrowsAsync<TException>(() => _run.StartAsync(launch));

        Assert.False(File.Exists(_run.LogPath));
    }
}
