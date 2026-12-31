using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class StartedScriptApprovalTests(ReaderWarmUp warm) : IClassFixture<ReaderWarmUp>, IAsyncDisposable
{
    private const string Before = "eins";
    private const string After = "zwei";
    private const string NoFile = "Der Wächter hat keine Datei gefunden, die dieser Befehl startet. Falls es eine gibt, hat niemand ihren Inhalt gesehen.";

    private readonly GuardFixture _guard = new();

    public ValueTask DisposeAsync() => _guard.DisposeAsync();

    [Theory]
    [InlineData("npx tsx a.ts", "a.ts")]
    [InlineData("rtk npx tsx a.ts", "a.ts")]
    [InlineData("pnpm tsx a.ts", "a.ts")]
    [InlineData("npm exec tsx a.ts", "a.ts")]
    [InlineData("tsx a.ts", "a.ts")]
    [InlineData("uv run a.py", "a.py")]
    [InlineData("timeout 5 uv run a.py", "a.py")]
    [InlineData("pipx run a.py", "a.py")]
    [InlineData("dotnet run a.cs", "a.cs")]
    [InlineData("Invoke-Pester a.Tests.ps1", "a.Tests.ps1")]
    [InlineData("deno run a.ts", "a.ts")]
    [InlineData("bun a.ts", "a.ts")]
    [InlineData("ruby a.rb", "a.rb")]
    [InlineData("perl a.pl", "a.pl")]
    [InlineData("php a.php", "a.php")]
    [InlineData(". .\\build", "build.ps1")]
    [InlineData("Import-Module .\\m", "m.psm1")]
    [InlineData("node index", "index.js")]
    [InlineData("python -m mod", "mod.py")]
    [InlineData("bash skript", "skript")]
    [InlineData("pwsh -File build.ps1.", "build.ps1")]
    [InlineData("$x = '.\\build'; & $x", "build.ps1")]
    public async Task Started_script_is_shown_and_asked_again_after_a_change(string command, string file)
    {
        await ChangedBetweenTwoCallsAsync(command, file);

        var asked = _guard.Approvals.Asked;
        Assert.Contains("| " + Before, asked[0].Summary);
        Assert.Contains("| " + After, asked[1].Summary);
    }

    [Theory]
    [InlineData("dotnet a.dll", "a.dll")]
    [InlineData("java -jar a.jar", "a.jar")]
    [InlineData("Start-Process .\\tool.exe", "tool.exe")]
    public async Task Started_program_is_bound_and_said_to_be_unreadable(string command, string file)
    {
        await ChangedBetweenTwoCallsAsync(command, file);

        Assert.Contains($"Den Inhalt von {file} hat niemand gesehen.\nBefehl: {command}", _guard.Approvals.Asked[0].Summary);
    }

    [Theory]
    [InlineData("bash -c ls")]
    [InlineData("node .")]
    [InlineData("Start-Process C:\\Windows\\System32\\whoami.exe")]
    public async Task Question_says_first_that_no_file_was_found(string command)
    {
        await StartAsync();

        await _guard.PowerShellAsync(command);

        Assert.Contains($"\n{NoFile}\nBefehl: {command}", Assert.Single(_guard.Approvals.Asked).Summary);
    }

    [Theory]
    [InlineData("pwsh -File build.ps1")]
    [InlineData("cmd /c build.ps1")]
    [InlineData(". .\\build.ps1")]
    public async Task Question_for_a_script_that_runs_names_it_first(string command)
    {
        await StartAsync();
        Put("build.ps1", Before);

        await _guard.PowerShellAsync(command);

        var summary = Assert.Single(_guard.Approvals.Asked).Summary;
        Assert.StartsWith($"Claude möchte eine Datei mit Befehlen starten: build.ps1\nBefehl: {command}\nIm Ordner: ", summary);
        Assert.Contains("\n\nDateien, die dabei laufen:\n\n", summary);
    }

    [Theory]
    [InlineData("[IO.File]::WriteAllText('a.ts', 'x')")]
    [InlineData("python -c \"open('a.ts')\"")]
    public async Task File_that_is_only_named_is_not_said_to_run(string command)
    {
        await StartAsync();
        Put("a.ts", Before);

        await _guard.PowerShellAsync(command);

        var summary = Assert.Single(_guard.Approvals.Asked).Summary;
        Assert.Contains("\n\nDateien, die der Befehl nennt:\n\n", summary);
        Assert.DoesNotContain("Dateien, die dabei laufen", summary);
        Assert.DoesNotContain("Befehlen starten", summary);
    }

    [Fact]
    public async Task Command_with_many_files_shows_ten_and_binds_all()
    {
        await StartAsync();
        var names = Enumerable.Range(0, 12).Select(i => $"s{i}.ps1").ToList();
        foreach (var name in names) Put(name, Before);
        var command = string.Join("; ", names.Select(name => ".\\" + name));
        await _guard.PowerShellAsync(command);
        _guard.Approvals.Grant();
        Put("s11.ps1", After);

        var reply = await _guard.PowerShellAsync(command);

        Assert.Equal("deny", reply.Decision);
        var asked = _guard.Approvals.Asked;
        Assert.NotEqual(asked[0].CallHash, asked[1].CallHash);
        Assert.Empty(asked[0].Kinds);
        Assert.Equal(11, asked[0].Summary.Split("\nDatei: ").Length);
        Assert.Contains("und 2 weitere Dateien, die hier nicht gezeigt werden.", asked[0].Summary);
    }

    [Theory]
    [InlineData("bash id_rsa", "id_rsa")]
    [InlineData(". .\\.env", ".env")]
    [InlineData("python .ssh/config", ".ssh/config")]
    [InlineData("pwsh -c Get-Content id_rsa", "id_rsa")]
    public async Task Secret_file_is_never_opened_or_shown(string command, string file)
    {
        await StartAsync();
        Directory.CreateDirectory(Path.Combine(_guard.World.Work, ".ssh"));
        Put(file, Before);
        using var held = new FileStream(Path.Combine(_guard.World.Work, file), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await _guard.PowerShellAsync(command);

        var summary = Assert.Single(_guard.Approvals.Asked).Summary;
        Assert.DoesNotContain("| " + Before, summary);
        Assert.DoesNotContain("nicht lesbar", summary);
    }

    [Theory]
    [InlineData("bash ..\\blocked\\key")]
    [InlineData("bash ..\\guard\\key")]
    public async Task File_the_guard_keeps_closed_is_denied_without_a_question(string command)
    {
        await StartAsync();
        foreach (var folder in new[] { _guard.World.Blocked, _guard.World.Protected })
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "key"), Before);
        }

        var reply = await _guard.PowerShellAsync(command);

        Assert.Equal("deny", reply.Decision);
        Assert.Empty(_guard.Approvals.Asked);
    }

    private async Task ChangedBetweenTwoCallsAsync(string command, string file)
    {
        await StartAsync();
        Put(file, Before);
        await _guard.PowerShellAsync(command);
        _guard.Approvals.Grant();
        Put(file, After);

        var reply = await _guard.PowerShellAsync(command);

        Assert.Equal("deny", reply.Decision);
        var asked = _guard.Approvals.Asked;
        Assert.Empty(asked[1].Kinds);
        Assert.NotEqual(asked[0].CallHash, asked[1].CallHash);
    }

    private Task<string> StartAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "PowerShell is switched on only on Windows");
        return _guard.StartAsync(powerShell: warm.Reader);
    }

    private void Put(string file, string content) => File.WriteAllText(Path.Combine(_guard.World.Work, file), content);
}
