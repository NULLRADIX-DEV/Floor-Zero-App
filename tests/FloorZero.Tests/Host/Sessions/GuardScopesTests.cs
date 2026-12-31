using System.Text.Json;
using FloorZero.Core;
using FloorZero.Core.Guarding;
using FloorZero.Host;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host.Sessions;

[Collection(typeof(EnvironmentCollection))]
public sealed class GuardScopesTests : IDisposable
{
    private readonly FloorZeroHome _home = new();
    private readonly HostSettings _settings = SettingsSamples.Create();
    private readonly string _worktree;
    private readonly string _otherWorktree;

    public GuardScopesTests()
    {
        _worktree = Directory.CreateDirectory(Path.Combine(FloorZeroPaths.Worktrees, "repo", "mine")).FullName;
        _otherWorktree = Directory.CreateDirectory(Path.Combine(FloorZeroPaths.Worktrees, "repo", "other")).FullName;
        File.WriteAllText(HostSettingsFile.FilePath, "{}");
    }

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Settings_file_and_guard_are_protected_paths()
    {
        Assert.Equal("guard", Write(HostSettingsFile.FilePath).Rule);
        Assert.Equal("guard", Write(GuardProgram.Path).Rule);
        Assert.Equal("guard", Write(PowerShellProgram.Path).Rule);
        Assert.Equal("guard", Write(Path.Combine(_settings.Account.ConfigDirectory, "settings.json")).Rule);
        Assert.Equal("guard", Write(Path.Combine(FloorZeroPaths.Outbox, "events")).Rule);
        Assert.Equal("guard", Write(Path.Combine(FloorZeroPaths.Sessions, "a.lock")).Rule);
        Assert.Equal("guard", Write(Path.Combine(_otherWorktree, "file.txt")).Rule);
    }

    [Fact]
    public void Claude_folder_of_the_worktree_is_protected()
    {
        Assert.Equal("guard", Write(Path.Combine(_worktree, ".claude", "settings.json")).Rule);
        Assert.Equal("guard", Write(Path.Combine(_worktree, ".claude", "agents", "new.md")).Rule);
    }

    [Fact]
    public void Own_files_of_the_worktree_are_writable() =>
        Assert.Equal(Verdict.Allow, Write(Path.Combine(_worktree, "src", "file.txt")).Verdict);

    [Fact]
    public void Block_list_of_the_settings_counts()
    {
        var folder = Path.Combine(Path.GetTempPath(), "blocked");
        string[] addresses = ["blocked.example.org", "acme/tool", "example.org/acme/tool", "not readable"];

        var scope = GuardScopes.For(_worktree, GuardProgram.Path, _settings with { Blocked = [folder, .. addresses] });

        // Nothing is dropped, the guard reads the entries itself
        Assert.Equal([folder], scope.BlockedFolders);
        Assert.Equal(addresses, scope.BlockedHosts);
        Assert.Equal(_worktree, scope.WorkFolder);
        Assert.False(scope.PlanPending);
    }

    [Fact]
    public void Server_and_program_names_reach_the_scope()
    {
        var settings = _settings with { BlockedServers = ["blocked"], PublishServers = ["cliphub"], PublishPrograms = ["clip-kit"] };

        var scope = GuardScopes.For(_worktree, GuardProgram.Path, settings);

        Assert.Equal(["blocked"], scope.BlockedServers);
        Assert.Equal(["cliphub"], scope.PublishServers);
        Assert.Equal(["clip-kit"], scope.PublishPrograms);
    }

    private GuardScope Scope() => GuardScopes.For(_worktree, GuardProgram.Path, _settings);

    private GuardDecision Write(string path) => GuardPolicy.Decide(
        new ToolRequest("s", "Write", JsonSerializer.SerializeToElement(new { file_path = path, content = "x" }), _worktree), Scope());
}
