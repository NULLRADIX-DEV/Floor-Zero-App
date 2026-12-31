using System.Diagnostics;
using System.Text.Json;
using FloorZero.Core;
using FloorZero.Engine.Accounts;
using FloorZero.Host;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Host;

// The real program is killed, so it needs the data protection of Windows and the test database
[Collection(typeof(EnvironmentCollection))]
public sealed class KilledProcessTests : IAsyncDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    // Longer than the poll for decisions, so one hangs in the database when claude goes on
    private const string PastTheNextLook = """{"sleepMs":4000}""";

    private HostWorld _world = null!;
    private Process? _host;
    private DatabaseProxy? _database;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            Kill();
            _host.Dispose();
        }

        _database?.Dispose();
        if (_world is not null)
        {
            await _world.DisposeAsync();
        }
    }

    [Fact]
    public async Task Line_typed_and_unread_survives_a_killed_host()
    {
        await StartAsync();
        Start(Init(HostWorld.ClaudeSessionId), Accept, Hold, Mark, Hang);
        await _host!.StandardInput.WriteLineAsync("merke Apfel");
        await _host.StandardInput.FlushAsync(Token);
        await _world.WaitForLogAsync("mark");
        var id = await _world.OnlySessionAsync();
        await HostWorld.WaitUntilAsync(() => SessionFile.Open(id) is { ClaudeSessionId: not null });

        Kill();

        Assert.Equal(["merke Apfel"], SessionFile.Open(id).Unread.Select(line => line.Text));
        Transcripts.Write(_world.Context.Settings.Account, HostWorld.ClaudeSessionId);
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));
        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));
        Assert.Equal($"merke Apfel\n\n{SessionRunner.ContinueMessage}", _world.Inputs()[^1]);
    }

    [Fact]
    public async Task Host_killed_during_the_final_save_does_not_run_the_session_again()
    {
        await StartAsync();
        var marker = Path.Combine(_world.Folder, "saving").Replace('\\', '/');
        await TestRepo.CommitFileAsync(_world.Repo, ".gitattributes", "*.slow filter=slow\n", "add attributes");
        // git add stays in this filter, so the save is under way
        await TestRepo.RunAsync(_world.Repo, "config", "filter.slow.clean", $"touch '{marker}'; sleep 60; cat");
        Start(WriteFile("work.slow"), Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));
        await HostWorld.WaitUntilAsync(() => File.Exists(marker));

        Kill();

        await TestRepo.RunAsync(_world.Repo, "config", "--unset", "filter.slow.clean");
        Assert.Equal("running", (await _world.SessionAsync()).State);
        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));
        Assert.Empty(_world.Launches);
        var session = await _world.SessionAsync();
        Assert.Equal("ended", session.State);
        Assert.Contains("work.slow", await TestRepo.RunAsync(session.WorkFolder, "show", "--name-only", "--format=", "HEAD"));
    }

    [Fact]
    public async Task Host_killed_as_claude_reads_the_order_can_be_resumed()
    {
        await StartAsync();
        Start(Init(HostWorld.ClaudeSessionId), Accept, Hang);
        await HostWorld.WaitUntilAsync(() => Directory.Exists(FloorZeroPaths.Sessions) && Directory.GetFiles(FloorZeroPaths.Sessions, "*.json").Length == 1);
        var path = Directory.GetFiles(FloorZeroPaths.Sessions, "*.json")[0];

        // The very write in which the order leaves the file
        var watch = Stopwatch.StartNew();
        while (UnreadLines(path) != 0)
        {
            Assert.True(watch.Elapsed < Limit, "The order was never read.");
        }

        // The host alone ends at once, its job object takes claude along
        _host!.Kill();
        Kill();

        Transcripts.Write(_world.Context.Settings.Account, HostWorld.ClaudeSessionId);
        _world.Script(Init(HostWorld.ClaudeSessionId), Accept, Result("fertig"));
        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));
        Assert.EndsWith($"{HostWorld.ClaudeSessionId}.jsonl", Assert.Single(_world.Launches).ResumeFrom);
    }

    [Fact]
    public async Task Host_killed_after_a_guard_failure_stays_held_with_a_hanging_database()
    {
        await StartAsync();
        Start(Init(HostWorld.ClaudeSessionId), Accept, Mark, PastTheNextLook, ToolUse("Bash", new { command = "ls" }), ToolDone("t1"), Hang);
        await _world.WaitForLogAsync("mark");

        await KillWhileTheDatabaseHangsAsync();

        Assert.Equal(3, await _world.ResumeAsync().WaitAsync(Limit, Token));
        Assert.Empty(_world.Launches);
        Assert.Contains("ohne den Wächter", (await _world.SessionAsync()).HoldReason);
    }

    [Fact]
    public async Task Host_killed_after_a_hook_appeared_in_the_repo_stays_held_with_a_hanging_database()
    {
        await StartAsync();
        var call = new { command = "ls" };
        Start(
            Init(HostWorld.ClaudeSessionId), Accept, Mark, PastTheNextLook,
            WriteFile(".claude/settings.json", """{"hooks":{"PermissionRequest":[]}}"""), ToolUse("Bash", call),
            Hook(GuardProgram.Before, "t1", "Bash", call), Hang);
        await _world.WaitForLogAsync("mark");

        await KillWhileTheDatabaseHangsAsync();

        Assert.Equal(3, await _world.ResumeAsync().WaitAsync(Limit, Token));
        Assert.Empty(_world.Launches);
        Assert.Contains("PermissionRequest", (await _world.SessionAsync()).HoldReason);
    }

    [Fact]
    public async Task Host_killed_after_the_result_with_a_hanging_database_does_not_run_again()
    {
        await StartAsync();
        Start(Init(HostWorld.ClaudeSessionId), Accept, Mark, PastTheNextLook, Result("fertig"));
        await _world.WaitForLogAsync("mark");

        await KillWhileTheDatabaseHangsAsync();

        Assert.Equal(0, await _world.ResumeAsync().WaitAsync(Limit, Token));
        Assert.Empty(_world.Launches);
        Assert.Equal("ended", (await _world.SessionAsync()).State);
    }

    // Some seconds after claude is done, far less than the host waits for the database
    private async Task KillWhileTheDatabaseHangsAsync()
    {
        _database!.Freeze();
        await Task.Delay(TimeSpan.FromSeconds(8), Token);
        Kill();
    }

    // Reads without getting in the way of the next write
    private static int UnreadLines(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(stream);
            return document.RootElement.GetProperty("Unread").GetArrayLength();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return -1;
        }
    }

    private async Task StartAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The connection is stored with the data protection of Windows");
        _world = await HostWorld.CreateAsync();
        new HostSettingsFile().Write(_world.Context.Settings);
        _database = new DatabaseProxy(_world.ConnectionString);
        new ConnectionStringStore().Save(_database.ConnectionString);
    }

    // The fake stands first in the PATH under the name of claude
    private void Start(params string[] script)
    {
        var programs = Directory.CreateDirectory(Path.Combine(_world.Folder, "programs")).FullName;
        FakeClaude.CopyAs(programs, "claude");
        var scriptPath = Path.Combine(_world.Folder, "script.jsonl");
        File.WriteAllLines(scriptPath, script);
        var info = new ProcessStartInfo(
            BuiltProgram.Path("floorzero"), ["run", "--repo", _world.Repo, "--text", "Arbeite", "--model", "haiku"])
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.Environment["PATH"] = programs + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        info.Environment["FAKE_CLAUDE_SCRIPT"] = scriptPath;
        info.Environment["FAKE_CLAUDE_LOG"] = _world.LogPath;
        info.Environment["FAKE_CLAUDE_VERSION"] = ClaudeProgram.TestedVersion;
        _host = Process.Start(info)!;
        _ = _host.StandardOutput.ReadToEndAsync(CancellationToken.None);
        _ = _host.StandardError.ReadToEndAsync(CancellationToken.None);
    }

    private void Kill()
    {
        if (!_host!.HasExited)
        {
            _host.Kill(entireProcessTree: true);
        }

        _host.WaitForExit();
    }
}
