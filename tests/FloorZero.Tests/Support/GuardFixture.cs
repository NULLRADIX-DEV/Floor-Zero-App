using FloorZero.Core.Guarding;
using FloorZero.Engine;
using FloorZero.Host.Guarding;

namespace FloorZero.Tests.Support;

public sealed class GuardFixture : IAsyncDisposable
{
    private GuardEndpoint? _endpoint;
    private string _token = string.Empty;

    public GuardWorld World { get; } = new();

    public GuardSessions Sessions { get; } = new();

    public FakeApprovals Approvals { get; } = new();

    public List<(Guid Session, string Text)> Problems { get; } = [];

    public Guid Session { get; } = Guid.NewGuid();

    public string Folder { get; private set; } = string.Empty;

    public string Url => _endpoint!.Url;

    public async Task<string> StartAsync(Func<ToolRequest, GuardScope, GuardDecision>? rules = null, IApprovals? approvals = null,
        TimeSpan? limit = null, string? folder = null, TimeSpan? approvalLimit = null,
        Func<string, CancellationToken, Task<RepoVerdict>>? repoCheck = null, PowerShellReader? powerShell = null)
    {
        Folder = folder ?? World.Work;
        _endpoint = await GuardEndpoint.StartAsync(Sessions, new GuardDecider(approvals ?? Approvals, repoCheck ?? RepoChecks.Allow, rules, limit, approvalLimit, powerShell), TestContext.Current.CancellationToken);
        _endpoint.Problem += (session, text) => Problems.Add((session, text));
        return _token = Sessions.Register(Session, World.Scope() with { WorkFolder = Folder });
    }

    public Task<GuardReply> PostAsync(string tool, object input) =>
        GuardClient.PostAsync(Url, $"Bearer {_token}", GuardClient.Call(tool, input, Folder));

    public Task<GuardReply> BashAsync(string command) => PostAsync("Bash", new { command });

    public Task<GuardReply> PowerShellAsync(string command, string stage = GuardProgram.Permission) =>
        GuardClient.PostAsync(Url, $"Bearer {_token}", GuardClient.Call("PowerShell", new { command }, Folder, stage, "toolu_1"));

    public Task<GuardReply> BeforeAsync(string command, string? toolUseId = "toolu_1") =>
        GuardClient.PostAsync(Url, $"Bearer {_token}", GuardClient.Call("Bash", new { command }, Folder, GuardProgram.Before, toolUseId));

    public async ValueTask DisposeAsync()
    {
        if (_endpoint is not null) await _endpoint.DisposeAsync();
        World.Dispose();
    }
}
