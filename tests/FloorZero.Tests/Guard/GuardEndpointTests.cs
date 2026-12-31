using System.Net;
using System.Net.NetworkInformation;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class GuardEndpointTests : IAsyncDisposable
{
    private readonly GuardFixture _guard = new();

    public ValueTask DisposeAsync() => _guard.DisposeAsync();

    [Fact]
    public async Task Allowed_call_is_allowed()
    {
        var token = await StartAsync();

        var reply = await PostAsync(token, Write(_guard.World.Work));

        Assert.Equal("allow", reply.Decision);
        Assert.Empty(_guard.Problems);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer ")]
    [InlineData("Bearer 00")]
    [InlineData("Basic {token}")]
    [InlineData("{token}")]
    [InlineData("Bearer {token}x")]
    public async Task Wrong_token_is_401(string? header)
    {
        var token = await StartAsync();

        var reply = await GuardClient.PostAsync(_guard.Url, header?.Replace("{token}", token), Write(_guard.World.Work));

        Assert.Equal(new GuardReply(HttpStatusCode.Unauthorized, string.Empty), reply);
    }

    [Fact]
    public async Task Token_has_32_random_bytes()
    {
        var token = await StartAsync();

        Assert.Matches("^[0-9a-f]{64}$", token);
        Assert.NotEqual(token, _guard.Sessions.Register(Guid.NewGuid(), _guard.World.Scope()));
    }

    [Fact]
    public async Task Token_of_other_session_uses_other_scope()
    {
        var token = await StartAsync();
        var other = _guard.Sessions.Register(Guid.NewGuid(), _guard.World.Scope() with { WorkFolder = _guard.World.Outside, ExtraWritable = [] });

        Assert.Equal("allow", (await PostAsync(token, Write(_guard.World.Work))).Decision);
        Assert.Equal("deny", (await PostAsync(other, Write(_guard.World.Work))).Decision);
    }

    [Fact]
    public async Task Updated_session_uses_new_scope()
    {
        var token = await StartAsync();

        _guard.Sessions.Update(_guard.Session, _guard.World.Scope() with { WorkFolder = _guard.World.Outside, ExtraWritable = [] });

        Assert.Equal("deny", (await PostAsync(token, Write(_guard.World.Work))).Decision);
    }

    [Fact]
    public async Task Removed_session_is_401()
    {
        var token = await StartAsync();

        _guard.Sessions.Remove(_guard.Session);

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(token, Write(_guard.World.Work))).Status);
        Assert.Throws<KeyNotFoundException>(() => _guard.Sessions.Update(_guard.Session, _guard.World.Scope()));
    }

    [Fact]
    public async Task New_token_of_a_session_replaces_the_old_one()
    {
        var token = await StartAsync();

        var next = _guard.Sessions.Register(_guard.Session, _guard.World.Scope());

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(token, Write(_guard.World.Work))).Status);
        Assert.Equal("allow", (await PostAsync(next, Write(_guard.World.Work))).Decision);
    }

    [Theory]
    [InlineData("""{"hook_event_name":"PermissionRequest","tool_input":{},"cwd":"/w"}""")]
    [InlineData("""{"hook_event_name":"PermissionRequest","tool_name":"Read","cwd":"/w"}""")]
    [InlineData("""{"hook_event_name":"PermissionRequest","tool_name":"Read","tool_input":{"file_path":"a"}}""")]
    [InlineData("""{"hook_event_name":"PermissionRequest","tool_name":1,"tool_input":{},"cwd":"/w"}""")]
    public async Task Unreadable_call_is_denied(string body)
    {
        var token = await StartAsync();

        var reply = await PostAsync(token, body);

        Assert.Equal("deny", reply.Decision);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("[]")]
    [InlineData("""{"tool_name":"Read","tool_input":{},"cwd":"/w"}""")]
    [InlineData("""{"hook_event_name":"PostToolUse","tool_name":"Read","tool_input":{},"cwd":"/w"}""")]
    [InlineData("""{"hook_event_name":"0","tool_name":"Read","tool_input":{},"cwd":"/w"}""")]
    public async Task Call_without_known_stage_is_refused(string body)
    {
        var token = await StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(token, body)).Status);
    }

    [Fact]
    public async Task Too_deep_call_is_refused()
    {
        var token = await StartAsync();
        var body = $$"""{"hook_event_name":"PermissionRequest","tool_name":"Read","tool_input":{"file_path":"a","x":{{new string('[', 70)}}{{new string(']', 70)}}},"cwd":"/w"}""";

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(token, body)).Status);
    }

    [Theory]
    [InlineData("ls", "ask")]
    [InlineData("gh repo delete acme/blocked", "ask")]
    [InlineData("gh pr merge 1", "deny")]
    public async Task First_stage_never_allows(string command, string decision)
    {
        await _guard.StartAsync();

        var reply = await _guard.BeforeAsync(command);

        Assert.Equal((GuardProgram.Before, decision), (reply.Stage, reply.Decision));
    }

    [Fact]
    public async Task First_stage_uses_no_approval()
    {
        await _guard.StartAsync();
        await _guard.BashAsync("gh repo delete acme/blocked");
        _guard.Approvals.Grant();

        await _guard.BeforeAsync("gh repo delete acme/blocked");

        Assert.Single(_guard.Approvals.Asked);
        Assert.Equal("allow", (await _guard.BashAsync("gh repo delete acme/blocked")).Decision);
    }

    [Fact]
    public async Task Second_stage_judges_the_rewritten_command()
    {
        await _guard.StartAsync();
        await _guard.BeforeAsync("git status");

        var reply = await _guard.BashAsync("gh repo delete acme/blocked");

        Assert.Equal((GuardProgram.Permission, "deny"), (reply.Stage, reply.Decision));
        Assert.Contains("gh repo delete acme/blocked", Assert.Single(_guard.Approvals.Asked).Summary);
    }

    [Fact]
    public async Task Asked_call_is_remembered()
    {
        await _guard.StartAsync();

        await _guard.BeforeAsync("ls", "toolu_7");

        Assert.True(_guard.Sessions.WasAsked(_guard.Session, "toolu_7"));
        Assert.False(_guard.Sessions.WasAsked(_guard.Session, "toolu_8"));
        Assert.False(_guard.Sessions.WasAsked(Guid.NewGuid(), "toolu_7"));
        _guard.Sessions.Remove(_guard.Session);
        Assert.False(_guard.Sessions.WasAsked(_guard.Session, "toolu_7"));
    }

    [Fact]
    public async Task Denied_call_is_not_remembered()
    {
        await _guard.StartAsync();

        await _guard.BeforeAsync("gh pr merge 1", "toolu_7");

        Assert.False(_guard.Sessions.WasAsked(_guard.Session, "toolu_7"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task First_stage_without_id_is_denied(string? toolUseId)
    {
        await _guard.StartAsync();

        Assert.Equal("deny", (await _guard.BeforeAsync("ls", toolUseId)).Decision);
    }

    [Fact]
    public async Task Rule_exception_is_denied()
    {
        var token = await StartAsync((request, _) => throw new InvalidOperationException("boom " + request.Input.GetRawText()));

        var reply = await PostAsync(token, Write(_guard.World.Work));

        Assert.Equal("deny", reply.Decision);
        Assert.DoesNotContain("boom", reply.Body);
        Assert.DoesNotContain("note.txt", reply.Body);
        var problem = Assert.Single(_guard.Problems);
        Assert.Equal(_guard.Session, problem.Session);
        Assert.Equal("Der Wächter konnte einen Aufruf nicht prüfen (InvalidOperationException). Er wurde abgelehnt.", problem.Text);
    }

    [Fact]
    public async Task Error_of_the_policy_is_reported()
    {
        var token = await StartAsync((_, _) => new GuardDecision(Verdict.Deny, "error", "kaputt"));

        Assert.Equal("deny", (await PostAsync(token, Write(_guard.World.Work))).Decision);
        Assert.Single(_guard.Problems);
    }

    [Fact]
    public async Task Problem_text_is_redacted()
    {
        var secret = TestSecret.GitHubToken();
        var token = await StartAsync((_, _) => throw new InvalidOperationException(secret));

        await PostAsync(token, Write(_guard.World.Work));

        Assert.DoesNotContain(secret, Assert.Single(_guard.Problems).Text);
    }

    [Fact]
    public async Task Listens_on_loopback_only()
    {
        var token = await StartAsync();

        var port = new Uri(_guard.Url).Port;
        var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(listener => listener.Port == port).ToList();
        Assert.Equal(IPAddress.Loopback, Assert.Single(listeners).Address);
        var reply = await GuardClient.PostAsync(_guard.Url, $"Bearer {token}", Write(_guard.World.Work), request => request.Headers.Host = $"localhost:{port}");
        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
    }

    [Theory]
    [InlineData("GET", "/guard")]
    [InlineData("POST", "/")]
    [InlineData("POST", "/guard/x")]
    public async Task Only_post_guard_exists(string method, string path)
    {
        var token = await StartAsync();

        var reply = await GuardClient.PostAsync(_guard.Url, $"Bearer {token}", Write(_guard.World.Work), request =>
        {
            request.Method = new HttpMethod(method);
            request.RequestUri = new Uri(_guard.Url + path);
        });

        Assert.Equal(HttpStatusCode.NotFound, reply.Status);
    }

    [Fact]
    public async Task Guard_program_gets_the_decision()
    {
        var token = await StartAsync();

        var result = await GuardProgram.RunAsync(Write(_guard.World.Outside), GuardProgram.Environment(_guard.Url, token));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("\"behavior\":\"deny\"", result.Output);
    }

    [Fact]
    public async Task Too_large_body_is_denied()
    {
        var token = await StartAsync();
        var input = GuardClient.Call("Write", new { file_path = Path.Combine(_guard.World.Work, "note.txt"), content = new string('x', 10 * 1024 * 1024) }, _guard.World.Work);

        var result = await GuardProgram.RunAsync(input, GuardProgram.Environment(_guard.Url, token));

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
    }

    private Task<string> StartAsync(Func<ToolRequest, GuardScope, GuardDecision>? rules = null) => _guard.StartAsync(rules);

    private Task<GuardReply> PostAsync(string token, string body) => GuardClient.PostAsync(_guard.Url, $"Bearer {token}", body);

    private string Write(string folder) =>
        GuardClient.Call("Write", new { file_path = Path.Combine(folder, "note.txt"), content = "x" }, _guard.World.Work);
}
