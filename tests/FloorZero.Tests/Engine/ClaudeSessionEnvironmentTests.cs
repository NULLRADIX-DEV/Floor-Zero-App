using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

[Collection(typeof(EnvironmentCollection))]
public sealed class ClaudeSessionEnvironmentTests : IAsyncDisposable
{
    private static readonly string[] Removed =
    [
        "OTEL_EXPORTER_OTLP_ENDPOINT", "BETA_TRACING_ENDPOINT", "ENABLE_BETA_TRACING_DETAILED", "MCP_CLIENT_SECRET", "AWS_BEARER_TOKEN_BEDROCK",
        "MAX_THINKING_TOKENS", "DISABLE_COMPACT", "DISABLE_AUTO_COMPACT", "DISABLE_PROMPT_CACHING", "DISABLE_PROMPT_CACHING_HAIKU",
        "ENABLE_TOOL_SEARCH", "ENABLE_CLAUDEAI_MCP_SERVERS", "API_TIMEOUT_MS", "DEBUG",
    ];

    private static readonly string[] InheritedNames =
    [
        "ANTHROPIC_API_KEY", "ANTHROPIC_BASE_URL", "CLAUDE_CODE_OAUTH_TOKEN", "CLAUDE_CODE_GIT_BASH_PATH", "CLAUDECODE", "FLOORZERO_HOME", "OTHER_TOOL_API_KEY",
        .. Removed, "HTTPS_PROXY",
    ];

    public static TheoryData<string> RemovedNames => [.. Removed];

    private readonly FakeClaudeRun _run = new();
    private readonly Dictionary<string, string?> _original = InheritedNames.ToDictionary(name => name, Environment.GetEnvironmentVariable);

    public async ValueTask DisposeAsync()
    {
        foreach (var (name, value) in _original)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        await _run.DisposeAsync();
    }

    [Fact]
    public async Task Inherited_login_address_and_mode_are_removed_but_git_bash_stays()
    {
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "inherited-key");
        Environment.SetEnvironmentVariable("ANTHROPIC_BASE_URL", "https://example.test");
        Environment.SetEnvironmentVariable("CLAUDE_CODE_OAUTH_TOKEN", "inherited-token");
        Environment.SetEnvironmentVariable("CLAUDE_CODE_GIT_BASH_PATH", "bash-path");
        Environment.SetEnvironmentVariable("CLAUDECODE", "1");

        var start = await StartAsync();

        var names = start.GetProperty("envNames").EnumerateArray().Select(name => name.GetString()).ToList();
        Assert.DoesNotContain("ANTHROPIC_API_KEY", names);
        Assert.DoesNotContain("ANTHROPIC_BASE_URL", names);
        Assert.DoesNotContain("CLAUDE_CODE_OAUTH_TOKEN", names);
        Assert.DoesNotContain("CLAUDECODE", names);
        Assert.Contains("CLAUDE_CODE_GIT_BASH_PATH", names);
        Assert.False(start.GetProperty("hasApiKey").GetBoolean());
    }

    [Fact]
    public async Task Secrets_the_host_inherited_are_removed_from_both_streams()
    {
        var key = new string('k', 40);
        Environment.SetEnvironmentVariable("OTHER_TOOL_API_KEY", key);
        var session = await _run.StartAsync(FakeClaudeScript.ToolResult($"key={key}"), $$"""{"stderr":"login {{key}}"}""");

        var events = await FakeClaudeRun.ReadAllAsync(session);
        await session.Exited.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal("key=[entfernt]", Assert.Single(events.OfType<ToolFinished>()).Output);
        Assert.Equal("login [entfernt]\n", session.ErrorOutput);
    }

    [Theory]
    [MemberData(nameof(RemovedNames))]
    public async Task Inherited_behavior_variables_are_removed(string name)
    {
        Environment.SetEnvironmentVariable(name, "value");
        Environment.SetEnvironmentVariable("HTTPS_PROXY", "http://proxy.test");

        var start = await StartAsync();

        var names = start.GetProperty("envNames").EnumerateArray().Select(item => item.GetString()).ToList();
        Assert.DoesNotContain(name, names);
        Assert.Contains("HTTPS_PROXY", names);
    }

    [Fact]
    public async Task Launch_api_key_replaces_the_inherited_one()
    {
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "inherited-key");
        _run.WriteScript();

        var session = await _run.StartAsync(_run.Launch() with { ApiKey = "launch-key" });
        await session.Exited.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var start = await _run.StartEntryAsync();
        Assert.True(start.GetProperty("hasApiKey").GetBoolean());
    }

    [Fact]
    public async Task Home_is_passed_as_resolved_path()
    {
        Environment.SetEnvironmentVariable("FLOORZERO_HOME", "relative-home");

        var start = await StartAsync();

        Assert.Equal(Path.GetFullPath("relative-home"), start.GetProperty("env").GetProperty("FLOORZERO_HOME").GetString());
    }

    private async Task<JsonElement> StartAsync()
    {
        _run.WriteScript();
        await _run.StartAsync();
        return await _run.StartEntryAsync();
    }
}
