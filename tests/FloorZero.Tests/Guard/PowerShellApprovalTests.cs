using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Engine;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class PowerShellApprovalTests(ReaderWarmUp warm) : IClassFixture<ReaderWarmUp>, IAsyncDisposable
{
    private const string Unclear = "nicht eindeutig lesbar";

    private readonly GuardFixture _guard = new();
    private readonly ReaderWarmUp _warm = warm;

    private string Script => Path.Combine(_guard.World.Work, "build.ps1");

    public ValueTask DisposeAsync() => _guard.DisposeAsync();

    [Fact]
    public async Task First_stage_asks_for_kinds_without_an_approval()
    {
        await StartAsync();

        var reply = await _guard.PowerShellAsync("Set-Content a.txt x", GuardProgram.Before);

        Assert.Equal("ask", reply.Decision);
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Theory]
    [InlineData(@"Get-Content ..\blocked\a.txt")]
    [InlineData("Get-ChildItem (")]
    public async Task First_stage_denies_what_no_answer_of_the_ceo_would_allow(string command)
    {
        await StartAsync();

        var reply = await _guard.PowerShellAsync(command, GuardProgram.Before);

        Assert.Equal("deny", reply.Decision);
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Fact]
    public async Task Second_stage_takes_the_kinds_of_the_rewritten_command()
    {
        await StartAsync();
        await _guard.PowerShellAsync("Get-ChildItem", GuardProgram.Before);

        var reply = await _guard.PowerShellAsync("Set-Content a.txt x");

        Assert.Equal("deny", reply.Decision);
        Assert.Equal([new StandingKind("set-content")], Assert.Single(_guard.Approvals.Asked).Kinds);
    }

    [Fact]
    public async Task Script_changed_between_the_stages_is_hashed_new()
    {
        await StartAsync();
        File.WriteAllText(Script, "Write-Output 1");
        await _guard.PowerShellAsync(@".\build.ps1", GuardProgram.Before);
        File.WriteAllText(Script, "Write-Output 2");

        await _guard.PowerShellAsync(@".\build.ps1");

        var asked = Assert.Single(_guard.Approvals.Asked);
        Assert.Equal(CalledHash("Write-Output 2"), Assert.Single(asked.Kinds).ContentHash);
        Assert.Contains("Write-Output 2", asked.Summary);
    }

    [Fact]
    public async Task Reading_command_passes_without_a_question()
    {
        await StartAsync();

        var reply = await _guard.PowerShellAsync("Get-ChildItem | Select-String TODO");

        Assert.Equal("allow", reply.Decision);
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Fact]
    public async Task Kinds_reach_the_approvals()
    {
        await StartAsync();

        await _guard.PowerShellAsync("Set-Content a.txt x; dotnet test");

        var asked = Assert.Single(_guard.Approvals.Asked);
        Assert.Equal([new StandingKind("set-content"), new StandingKind("dotnet test")], asked.Kinds);
        Assert.StartsWith("Claude möchte zum ersten Mal mehrere Dinge tun (set-content, dotnet test).\n", asked.Summary);
        Assert.EndsWith($"\nBefehl: Set-Content a.txt x; dotnet test\nIm Ordner: {_guard.World.Work}", asked.Summary);
    }

    [Theory]
    [InlineData("gh repo delete acme/blocked")]
    [InlineData("Invoke-Expression $x")]
    public async Task Question_for_one_call_has_no_kinds(string command)
    {
        await StartAsync();

        await _guard.PowerShellAsync(command);

        Assert.Empty(Assert.Single(_guard.Approvals.Asked).Kinds);
    }

    [Fact]
    public async Task Changed_script_gives_another_call_hash()
    {
        await StartAsync();
        File.WriteAllText(Script, "Write-Output 1");
        await _guard.PowerShellAsync(@".\build.ps1");
        _guard.Approvals.Grant();
        File.WriteAllText(Script, "Write-Output 2");

        var reply = await _guard.PowerShellAsync(@".\build.ps1");

        Assert.Equal("deny", reply.Decision);
        Assert.Equal(2, _guard.Approvals.Asked.Select(a => a.CallHash).Distinct().Count());
    }

    [Theory]
    [InlineData("fail")]
    [InlineData("half")]
    [InlineData("nothing")]
    public async Task Broken_reader_denies(string wish)
    {
        await _guard.StartAsync(powerShell: new PowerShellReader(PowerShellProgram.Fake));

        var reply = await _guard.PowerShellAsync(wish);

        Assert.Equal("deny", reply.Decision);
        Assert.Contains(Unclear, reply.Reason);
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Fact]
    public async Task Reader_that_takes_too_long_denies()
    {
        await _guard.StartAsync(powerShell: new PowerShellReader(PowerShellProgram.Fake, TimeSpan.FromMilliseconds(200)));

        Assert.Equal("deny", (await _guard.PowerShellAsync("slow")).Decision);
    }

    [Fact]
    public async Task Reader_that_cannot_start_denies()
    {
        await _guard.StartAsync(powerShell: new PowerShellReader(Path.Combine(_guard.World.Root, "no-such-program")));

        Assert.Equal("deny", (await _guard.PowerShellAsync("Get-ChildItem")).Decision);
        Assert.Single(_guard.Problems);
    }

    [Fact]
    public async Task Without_a_reader_the_call_is_denied()
    {
        await _guard.StartAsync();

        var reply = await _guard.PowerShellAsync("Get-ChildItem");

        Assert.Equal("deny", reply.Decision);
        Assert.Contains(Unclear, reply.Reason);
    }

    [Fact]
    public async Task Unreachable_database_denies_kinds_but_not_reading()
    {
        var gone = new ApprovalStore(new Database("Server=127.0.0.1;Port=1;Database=none;Connection Timeout=1"), Guid.NewGuid());
        await StartAsync(gone);

        var write = await _guard.PowerShellAsync("Set-Content a.txt x");
        var read = await _guard.PowerShellAsync("Get-ChildItem");

        Assert.Equal(("deny", "allow"), (write.Decision, read.Decision));
    }

    [Fact]
    public async Task Push_in_powershell_is_inspected()
    {
        using var folder = new TempFolder();
        var repo = await TestRepo.CreateAsync(folder.Path);
        await TestRemote.AddAsync(repo, folder.Path);
        await TestRepo.RunAsync(repo, "switch", "-c", "feature/new");
        await TestRepo.CommitFileAsync(repo, "config.txt", TestSecret.GitHubToken(), "add config");
        await _guard.StartAsync(folder: repo, powerShell: _warm.Reader);

        var reply = await _guard.PowerShellAsync("git push -u origin feature/new");

        Assert.Equal("deny", reply.Decision);
        Assert.Contains("config.txt", reply.Reason);
    }

    private Task<string> StartAsync(IApprovals? approvals = null)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "PowerShell is switched on only on Windows");
        return _guard.StartAsync(approvals: approvals, powerShell: _warm.Reader);
    }

    private string CalledHash(string content) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(content)));
}
