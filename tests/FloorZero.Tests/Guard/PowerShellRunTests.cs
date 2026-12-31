using System.Text.Json;
using FloorZero.Data;
using FloorZero.Host.Guarding;
using FloorZero.Tests.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

// The built guard program, the endpoint, the real reader and the database together
public sealed class PowerShellRunTests(DatabaseFixture fixture, ReaderWarmUp warm)
    : IClassFixture<DatabaseFixture>, IClassFixture<ReaderWarmUp>, IDisposable
{
    private readonly GuardWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    [Fact]
    public async Task Command_is_held_until_its_kind_is_allowed_and_a_script_again_after_a_change()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = await CompanySeed.AddCompanyAsync(db, Ct);
        var store = new ApprovalStore(db, company);
        var sessions = new GuardSessions();
        await using var endpoint = await GuardEndpoint.StartAsync(sessions, new GuardDecider(store, RepoChecks.Allow, powerShell: warm.Reader), Ct);
        var first = sessions.Register(await CompanySeed.AddSessionAsync(db, company, Ct), _world.Scope());
        var second = sessions.Register(await CompanySeed.AddSessionAsync(db, company, Ct), _world.Scope());
        var script = Path.Combine(_world.Work, "build.ps1");
        File.WriteAllText(script, "Write-Output 'eins'");

        Task<string> RunAsync(string session, string command) => CallAsync(endpoint.Url, session, command);

        async Task GrantAsync() => await store.DecideAsync(Assert.Single(await store.ListOpenAsync(Ct)).Id, granted: true, Ct);

        Assert.Equal("allow", await RunAsync(first, "Get-ChildItem"));
        Assert.Empty(await store.ListOpenAsync(Ct));

        Assert.Equal("deny", await RunAsync(first, "Set-Content a.txt x"));
        await GrantAsync();
        Assert.Equal("allow", await RunAsync(second, "Set-Content b.txt y"));

        Assert.Equal("deny", await RunAsync(first, "./build.ps1"));
        await GrantAsync();
        Assert.Equal("allow", await RunAsync(second, "./build.ps1"));

        File.WriteAllText(script, "Write-Output 'zwei'");
        Assert.Equal("deny", await RunAsync(second, "./build.ps1"));
        var again = Assert.Single(await store.ListOpenAsync(Ct));
        Assert.True(Assert.Single(again.Kinds).Changed);
        Assert.Contains("Write-Output 'zwei'", again.Summary);
    }

    // Both stages as the CLI runs them, the answer of the second one decides
    private async Task<string> CallAsync(string url, string token, string command)
    {
        var environment = GuardProgram.Environment(url, token);
        var before = await AnswerAsync(environment, GuardProgram.Before, command);
        Assert.Equal("ask", before.GetProperty("permissionDecision").GetString());
        var permission = await AnswerAsync(environment, GuardProgram.Permission, command);
        return permission.GetProperty("decision").GetProperty("behavior").GetString()!;
    }

    private async Task<JsonElement> AnswerAsync(Dictionary<string, string?> environment, string stage, string command)
    {
        var input = GuardClient.Call("PowerShell", new { command }, _world.Work, stage, "toolu_1");
        var result = await GuardProgram.RunAsync(input, environment);
        Assert.Equal(0, result.ExitCode);
        using var answer = JsonDocument.Parse(result.Output);
        return answer.RootElement.GetProperty("hookSpecificOutput").Clone();
    }
}
