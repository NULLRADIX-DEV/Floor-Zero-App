using System.Text;
using System.Text.Json;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class GuardProgramTests
{
    private const string Allow = """{"event":"PermissionRequest","decision":"allow","reason":"Keine Regel greift."}""";
    private const string Ask = """{"event":"PreToolUse","decision":"ask","reason":"Keine Regel greift."}""";

    private readonly string _token = Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Allow_is_passed_through()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Allow);
        var input = GuardProgram.Input(GuardProgram.Permission);

        var result = await GuardProgram.RunAsync(input, GuardProgram.Environment(host.Url, _token));

        var hook = AssertAnswered(result, GuardProgram.Permission);
        var decision = hook.GetProperty("decision");
        Assert.Equal("allow", decision.GetProperty("behavior").GetString());
        Assert.False(decision.TryGetProperty("message", out _));
        var request = Assert.Single(host.Requests);
        Assert.Equal(("POST", "/guard", $"Bearer {_token}"), (request.Method, request.Path, request.Authorization));
        Assert.Equal(input, Encoding.UTF8.GetString(request.Body));
    }

    [Theory]
    [InlineData("ask")]
    [InlineData("deny")]
    public async Task First_stage_answer_carries_decision_and_reason(string decision)
    {
        const string reason = "Geschützt: \"x\" \\ Ende";
        await using var host = await FakeGuardHost.StartAsync(200, Answer(GuardProgram.Before, decision, reason));

        var hook = AssertAnswered(await RunAsync(host.Url), GuardProgram.Before);

        Assert.Equal(decision, hook.GetProperty("permissionDecision").GetString());
        Assert.Equal(reason, hook.GetProperty("permissionDecisionReason").GetString());
    }

    [Fact]
    public async Task Deny_carries_reason()
    {
        const string reason = "Geschützt: \"x\" \\ Ende";
        await using var host = await FakeGuardHost.StartAsync(200, Answer(GuardProgram.Permission, "deny", reason));

        var hook = AssertAnswered(await RunAsync(host.Url, GuardProgram.Permission), GuardProgram.Permission);

        var decision = hook.GetProperty("decision");
        Assert.Equal("deny", decision.GetProperty("behavior").GetString());
        Assert.Equal(reason, decision.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Missing_garbage_collector_library_never_lets_a_call_through()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Allow);
        var environment = GuardProgram.Environment(host.Url, _token);
        environment["DOTNET_GCName"] = "missing-collector.dll";

        var result = await GuardProgram.RunAsync(GuardProgram.Input(GuardProgram.Permission), environment);

        TestContext.Current.TestOutputHelper!.WriteLine($"exit {result.ExitCode}, output '{result.Output}', error '{result.Error}'");
        Assert.NotEqual(0, result.ExitCode);
        Assert.DoesNotContain("allow", result.Output);
        Assert.Empty(host.Requests);
    }

    [Fact]
    public async Task Proxy_variables_are_ignored()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Ask);
        var environment = GuardProgram.Environment(host.Url, _token);
        var proxy = $"http://127.0.0.1:{GuardProgram.FreePort()}";
        environment["HTTP_PROXY"] = proxy;
        environment["ALL_PROXY"] = proxy;

        AssertAnswered(await GuardProgram.RunAsync(GuardProgram.HookInput, environment), GuardProgram.Before);
    }

    [Theory]
    [InlineData("PreToolUse", "PreToolUse", "allow")]
    [InlineData("PermissionRequest", "PermissionRequest", "ask")]
    [InlineData("PreToolUse", "PermissionRequest", "allow")]
    [InlineData("PermissionRequest", "PreToolUse", "ask")]
    [InlineData("PermissionRequest", "PreToolUse", "deny")]
    public async Task Allow_in_the_first_stage_exits_2(string stage, string answered, string decision)
    {
        await using var host = await FakeGuardHost.StartAsync(200, Answer(answered, decision, "x"));

        AssertRefused(await RunAsync(host.Url, stage));
    }

    [Theory]
    [InlineData("""{"hook_event_name":"PostToolUse","tool_name":"Bash"}""")]
    [InlineData("""{"hook_event_name":"pretooluse","tool_name":"Bash"}""")]
    [InlineData("""{"hook_event_name":1}""")]
    [InlineData("""{"tool_name":"Bash"}""")]
    public async Task Unknown_event_exits_2(string input)
    {
        await using var host = await FakeGuardHost.StartAsync(200, Ask);

        AssertRefused(await GuardProgram.RunAsync(input, GuardProgram.Environment(host.Url, _token)));
        Assert.Empty(host.Requests);
    }

    [Fact]
    public async Task Too_deep_input_exits_2()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Ask);
        var input = $$"""{"hook_event_name":"PreToolUse","x":{{new string('[', 70)}}{{new string(']', 70)}}}""";

        AssertRefused(await GuardProgram.RunAsync(input, GuardProgram.Environment(host.Url, _token)));
        Assert.Empty(host.Requests);
    }

    [Fact]
    public async Task Broken_output_pipe_exits_2()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Ask);
        var info = GuardProgram.Start(GuardProgram.Environment(host.Url, _token));

        var result = await GuardProgram.RunAsync(info, GuardProgram.HookInput, readOutput: false);

        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public async Task Input_that_never_ends_exits_2()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Ask);
        var info = GuardProgram.Start(GuardProgram.Environment(host.Url, _token));

        var result = await GuardProgram.RunAsync(info, GuardProgram.HookInput, closeInput: false);

        AssertRefused(result);
        Assert.InRange(result.Elapsed, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(19));
    }

    [Fact]
    public async Task Host_unreachable_exits_2() => AssertRefused(await RunAsync($"http://127.0.0.1:{GuardProgram.FreePort()}"));

    [Fact]
    public async Task Host_timeout_exits_2()
    {
        await using var host = await FakeGuardHost.StartAsync(context => Task.Delay(TimeSpan.FromSeconds(60), context.RequestAborted));

        var result = await RunAsync(host.Url);

        AssertRefused(result);
        Assert.InRange(result.Elapsed, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(19));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("[]")]
    [InlineData("{\"tool_name\":\"Bash\"} x")]
    public async Task Broken_input_exits_2(string input)
    {
        await using var host = await FakeGuardHost.StartAsync(200, Allow);

        AssertRefused(await GuardProgram.RunAsync(input, GuardProgram.Environment(host.Url, _token)));
        Assert.Empty(host.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"decision":"ask","reason":"x"}""")]
    [InlineData("""{"event":"PreToolUse","decision":"ask"}""")]
    [InlineData("""{"event":"PreToolUse","decision":"ask","reason":1}""")]
    [InlineData("""{"event":"PreToolUse","decision":"ask","reason":"x","more":true}""")]
    [InlineData("""{"event":"PreToolUse","decision":"deny","decision":"ask","reason":"x"}""")]
    [InlineData("""{"event":"PreToolUse","decision":"ask","reason":"x"}{}""")]
    public async Task Broken_answer_exits_2(string body)
    {
        await using var host = await FakeGuardHost.StartAsync(200, body);

        AssertRefused(await RunAsync(host.Url));
    }

    [Theory]
    [InlineData("Ask")]
    [InlineData("maybe")]
    [InlineData("")]
    public async Task Unknown_decision_exits_2(string decision)
    {
        await using var host = await FakeGuardHost.StartAsync(200, Answer(GuardProgram.Before, decision, "x"));

        AssertRefused(await RunAsync(host.Url));
    }

    [Fact]
    public async Task Oversized_answer_exits_2()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Answer(GuardProgram.Before, "ask", new string('x', 100_000)));

        AssertRefused(await RunAsync(host.Url));
    }

    [Theory]
    [InlineData(500)]
    [InlineData(401)]
    [InlineData(201)]
    public async Task Status_500_exits_2(int status)
    {
        await using var host = await FakeGuardHost.StartAsync(status, Allow);

        AssertRefused(await RunAsync(host.Url));
    }

    [Fact]
    public async Task Redirect_exits_2()
    {
        await using var target = await FakeGuardHost.StartAsync(200, Allow);
        await using var host = await FakeGuardHost.StartAsync(context =>
        {
            context.Response.StatusCode = 307;
            context.Response.Headers.Location = $"{target.Url}/guard";
            return Task.CompletedTask;
        });

        AssertRefused(await RunAsync(host.Url));
        Assert.Empty(target.Requests);
    }

    [Theory]
    [InlineData("http://localhost:{port}")]
    [InlineData("http://[::1]:{port}")]
    [InlineData("https://127.0.0.1:{port}")]
    [InlineData("http://127.0.0.1:{port}/")]
    [InlineData("http://127.0.0.1:{port}/x")]
    [InlineData("http://user@127.0.0.1:{port}")]
    [InlineData("http://127.0.0.1.example.org:{port}")]
    [InlineData("http://127.1:{port}")]
    [InlineData("http://127.0.0.1:{port}\n")]
    public async Task Foreign_address_exits_2(string address)
    {
        await using var host = await FakeGuardHost.StartAsync(200, Allow);

        AssertRefused(await RunAsync(address.Replace("{port}", host.Port.ToString())));
        Assert.Empty(host.Requests);
    }

    [Theory]
    [InlineData("FLOORZERO_GUARD_URL")]
    [InlineData("FLOORZERO_GUARD_TOKEN")]
    public async Task Missing_environment_exits_2(string variable)
    {
        await using var host = await FakeGuardHost.StartAsync(200, Allow);
        var environment = GuardProgram.Environment(host.Url, _token);
        environment.Remove(variable);

        AssertRefused(await GuardProgram.RunAsync(GuardProgram.HookInput, environment));
        Assert.Empty(host.Requests);
    }

    [Fact]
    public async Task Token_that_is_no_header_value_exits_2()
    {
        await using var host = await FakeGuardHost.StartAsync(200, Allow);

        var result = await GuardProgram.RunAsync(GuardProgram.HookInput, GuardProgram.Environment(host.Url, $"{_token}\r\nX: y"));

        AssertRefused(result);
        Assert.Equal("Der Wächter hat den Aufruf angehalten: Fehler im Wächter-Programm.", result.Error);
    }

    private Task<GuardRunResult> RunAsync(string url, string stage = GuardProgram.Before) =>
        GuardProgram.RunAsync(GuardProgram.Input(stage), GuardProgram.Environment(url, _token));

    private static string Answer(string stage, string decision, string reason) =>
        JsonSerializer.Serialize(new { @event = stage, decision, reason });

    private void AssertRefused(GuardRunResult result)
    {
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.NotEmpty(result.Error.Trim());
        Assert.DoesNotContain(_token, result.Error);
    }

    private JsonElement AssertAnswered(GuardRunResult result, string stage)
    {
        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.DoesNotContain(_token, result.Output);
        using var output = JsonDocument.Parse(result.Output);
        var hook = output.RootElement.GetProperty("hookSpecificOutput").Clone();
        Assert.Equal(stage, hook.GetProperty("hookEventName").GetString());
        return hook;
    }
}
