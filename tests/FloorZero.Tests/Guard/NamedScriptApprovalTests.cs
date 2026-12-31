using FloorZero.Core.Sessions;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class NamedScriptApprovalTests(ReaderWarmUp warm) : IClassFixture<ReaderWarmUp>, IAsyncDisposable
{
    private const string Before = "Write-Output 'eins'";
    private const string After = "Write-Output 'zwei'";
    private const string Blind = "Der Wächter kann nicht prüfen";

    private readonly GuardFixture _guard = new();

    public ValueTask DisposeAsync() => _guard.DisposeAsync();

    [Theory]
    [InlineData("pwsh -File build.ps1", "build.ps1")]
    [InlineData("pwsh -File ./build.ps1", "build.ps1")]
    [InlineData("pwsh -NoProfile -- build.ps1", "build.ps1")]
    [InlineData("pwsh -File:build.ps1", "build.ps1")]
    [InlineData("pwsh -File \"my build.ps1\"", "my build.ps1")]
    [InlineData("pwsh -File ('bui' + 'ld.ps1')", "build.ps1")]
    [InlineData("powershell -Command \".\\build.ps1 -Fast\"", "build.ps1")]
    [InlineData(". .\\build.ps1", "build.ps1")]
    [InlineData("$x = '.\\build.ps1'; & $x", "build.ps1")]
    [InlineData("$n = 'build'; pwsh -File \"$n.ps1\"", "build.ps1")]
    [InlineData("$d = 'sub'; pwsh -File \"$d\\build.ps1\"", "sub/build.ps1")]
    [InlineData("cd sub; pwsh -File build.ps1", "sub/build.ps1")]
    [InlineData("Start-Process pwsh -WorkingDirectory sub -ArgumentList '-File', 'build.ps1'", "sub/build.ps1")]
    [InlineData("Start-Process .\\build.ps1", "build.ps1")]
    [InlineData("cmd /c t.bat", "t.bat")]
    [InlineData("cmd /c \"cd sub && t.bat\"", "sub/t.bat")]
    [InlineData("pwsh -File ..\\outside\\o.ps1", "../outside/o.ps1")]
    [InlineData("cmd /c \"t.bat now\"", "t.bat")]
    [InlineData("explorer t.bat", "t.bat")]
    [InlineData("python a.py", "a.py")]
    [InlineData("Import-Module .\\m.psm1", "m.psm1")]
    public async Task Named_script_is_shown_and_asked_again_after_a_change(string command, string file)
    {
        await StartAsync();
        Put(file, Before);
        await _guard.PowerShellAsync(command);
        _guard.Approvals.Grant();
        Put(file, After);

        var reply = await _guard.PowerShellAsync(command);

        Assert.Equal("deny", reply.Decision);
        var asked = _guard.Approvals.Asked;
        Assert.Contains("| " + Before, asked[0].Summary);
        Assert.Contains("| " + After, asked[1].Summary);
        Assert.Empty(asked[1].Kinds);
        Assert.NotEqual(asked[0].CallHash, asked[1].CallHash);
    }

    [Fact]
    public async Task Named_script_that_is_not_there_is_said_and_asked_again_when_it_appears()
    {
        await StartAsync();
        await _guard.PowerShellAsync("pwsh -File later.ps1");
        _guard.Approvals.Grant();
        Put("later.ps1", Before);

        var reply = await _guard.PowerShellAsync("pwsh -File later.ps1");

        Assert.Equal("deny", reply.Decision);
        Assert.Contains("Datei: later.ps1\nnicht gefunden", _guard.Approvals.Asked[0].Summary);
    }

    [Fact]
    public async Task Named_script_that_cannot_be_opened_is_said()
    {
        await StartAsync();
        Put("held.ps1", Before);
        using var held = new FileStream(Path.Combine(_guard.World.Work, "held.ps1"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await _guard.PowerShellAsync("pwsh -File held.ps1");

        Assert.Contains("held.ps1\nnicht lesbar", Assert.Single(_guard.Approvals.Asked).Summary);
    }

    [Theory]
    [InlineData("pwsh -File ..\\blocked\\a.ps1")]
    [InlineData(". ..\\blocked\\a.ps1")]
    public async Task Named_script_in_a_blocked_folder_is_denied_unread(string command)
    {
        await StartAsync();
        Directory.CreateDirectory(_guard.World.Blocked);
        File.WriteAllText(Path.Combine(_guard.World.Blocked, "a.ps1"), Before);

        var reply = await _guard.PowerShellAsync(command);

        Assert.Equal("deny", reply.Decision);
        Assert.Empty(_guard.Approvals.Asked);
    }

    [Theory]
    [InlineData(".\\build.ps1")]
    [InlineData("pwsh -File build.ps1")]
    public async Task Nothing_an_agent_reads_holds_the_script_or_what_the_guard_leaves_out(string command)
    {
        await StartAsync();
        Put("build.ps1", Before);

        var reply = await _guard.PowerShellAsync(command);
        var message = DecisionMessage.Of(granted: true, _guard.Approvals.Asked[0].Summary);

        foreach (var text in new[] { reply.Reason, message })
        {
            Assert.DoesNotContain(Before, text);
            Assert.DoesNotContain(Blind, text);
            Assert.DoesNotContain("SHA-256", text);
        }

        Assert.Equal($"Der CEO hat zugestimmt. Wiederhole genau diesen Aufruf:\nBefehl: {command}\nIm Ordner: {_guard.World.Work}", message);
    }

    private Task<string> StartAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "PowerShell is switched on only on Windows");
        return _guard.StartAsync(powerShell: warm.Reader);
    }

    private void Put(string file, string content)
    {
        var path = Path.Combine(_guard.World.Work, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
