using System.Diagnostics;
using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class FakeClaudeTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Plays_script_and_logs_input()
    {
        var script = WriteScript(
            """{"emit":{"type":"system","subtype":"init"}}""",
            """{"raw":"partial"}""",
            """{"waitInput":true}""",
            """{"emit":{"type":"result"}}""",
            """{"exit":0}""");

        var result = await RunAsync(script, ["--model", "haiku"], ["first line"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("{\"type\":\"system\",\"subtype\":\"init\"}\npartial{\"type\":\"result\"}\n", result.Output);
        var log = FakeClaudeLog.Read(LogPath);
        var start = log[0];
        Assert.Equal("start", start.GetProperty("kind").GetString());
        Assert.Equal(["--model", "haiku"], start.GetProperty("args").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("1", start.GetProperty("env").GetProperty("DISABLE_AUTOUPDATER").GetString());
        Assert.True(start.GetProperty("hasApiKey").GetBoolean());
        Assert.Equal("input", log[1].GetProperty("kind").GetString());
        Assert.Equal("first line", log[1].GetProperty("line").GetString());
        Assert.Single(log, entry => entry.HasKind("input"));
        Assert.DoesNotContain(SecretKey, File.ReadAllText(LogPath));
    }

    [Fact]
    public async Task Accept_input_replays_the_message_id()
    {
        var script = WriteScript("""{"acceptInput":true}""");
        var line = ClaudeInput.UserMessage("message-7", "hello");

        var result = await RunAsync(script, [], [line]);

        var events = ClaudeEventReader.Read(result.Output.TrimEnd());
        Assert.Equal("message-7", Assert.IsType<MessageAccepted>(Assert.Single(events)).MessageId);
    }

    [Fact]
    public async Task Exits_with_given_code()
    {
        var script = WriteScript("""{"exit":3}""", """{"emit":{"type":"never"}}""");

        var result = await RunAsync(script, [], []);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("", result.Output);
    }

    [Fact]
    public async Task Wait_interrupt_logs_lines_until_interrupt_arrives()
    {
        var script = WriteScript("""{"waitInterrupt":true}""", """{"emit":{"type":"after"}}""");
        var interrupt = ClaudeInput.Interrupt("req-1");

        var result = await RunAsync(script, [], ["noise", interrupt]);

        Assert.Equal("{\"type\":\"after\"}\n", result.Output);
        Assert.Equal(["noise", interrupt], FakeClaudeLog.Read(LogPath).Skip(1).Select(entry => entry.GetProperty("line").GetString()));
    }

    [Fact]
    public async Task Spawn_child_logs_pid_of_a_running_process()
    {
        var script = WriteScript("""{"spawnChild":true}""");

        var result = await RunAsync(script, [], []);

        var pid = FakeClaudeLog.Read(LogPath).Single(entry => entry.HasKind("child")).GetProperty("pid").GetInt32();
        using var child = Process.GetProcessById(pid);
        try
        {
            Assert.False(child.HasExited);
        }
        finally
        {
            child.Kill();
        }

        Assert.Equal(0, result.ExitCode);
    }

    [Theory]
    [InlineData("""{"waitInput":true}""")]
    [InlineData("""{"waitInterrupt":true}""")]
    public async Task Closed_input_while_waiting_exits_with_error(string instruction)
    {
        var script = WriteScript(instruction, """{"emit":{"type":"after"}}""");

        var result = await RunAsync(script, [], []);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("", result.Output);
    }

    [Fact]
    public async Task Killing_the_process_tree_removes_the_spawned_child()
    {
        var script = WriteScript("""{"spawnChild":true}""", """{"waitInput":true}""");
        using var process = Process.Start(CreateStartInfo(script, []))!;
        var cancellation = TestContext.Current.CancellationToken;

        var entries = await FakeClaudeLog.WaitForAsync(LogPath, log => log.Any(entry => entry.HasKind("child")), cancellation);
        using var child = Process.GetProcessById(entries.Single(entry => entry.HasKind("child")).GetProperty("pid").GetInt32());
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(cancellation);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await child.WaitForExitAsync(timeout.Token);
        Assert.True(child.HasExited);
    }

    [Fact]
    public async Task Log_can_be_polled_without_pause_while_the_fake_writes()
    {
        const int lines = 300;
        var script = WriteScript(Enumerable.Repeat("""{"waitInput":true}""", lines).ToArray());
        using var process = Process.Start(CreateStartInfo(script, []))!;
        var cancellation = TestContext.Current.CancellationToken;
        var feeding = Task.Run(async () =>
        {
            for (var index = 0; index < lines; index++)
            {
                await process.StandardInput.WriteLineAsync($"line {index}".AsMemory(), cancellation);
            }

            process.StandardInput.Close();
        }, cancellation);

        IReadOnlyList<JsonElement> entries;
        var deadline = Stopwatch.StartNew();
        while ((entries = FakeClaudeLog.Read(LogPath)).Count(entry => entry.HasKind("input")) < lines)
        {
            Assert.True(deadline.Elapsed < TimeSpan.FromSeconds(10), "The fake did not log all input lines");
        }

        await feeding;
        await process.WaitForExitAsync(cancellation);
        Assert.Equal(0, process.ExitCode);
        Assert.Equal("line 299", entries[^1].GetProperty("line").GetString());
    }

    [Fact]
    public async Task Without_script_exits_cleanly()
    {
        var result = await RunAsync(null, [], []);

        Assert.Equal(0, result.ExitCode);
    }

    private const string SecretKey = "sk-test-secret-value";

    private string LogPath => Path.Combine(_folder.Path, "log.jsonl");

    private string WriteScript(params string[] instructions)
    {
        var path = Path.Combine(_folder.Path, "script.jsonl");
        File.WriteAllLines(path, instructions);
        return path;
    }

    private ProcessStartInfo CreateStartInfo(string? script, string[] arguments)
    {
        var info = new ProcessStartInfo(FakeClaude.Path)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["FAKE_CLAUDE_LOG"] = LogPath;
        info.Environment["ANTHROPIC_API_KEY"] = SecretKey;
        info.Environment["DISABLE_AUTOUPDATER"] = "1";
        if (script is not null)
        {
            info.Environment["FAKE_CLAUDE_SCRIPT"] = script;
        }

        return info;
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string? script, string[] arguments, string[] input)
    {
        var info = CreateStartInfo(script, arguments);
        using var process = Process.Start(info)!;
        var cancellation = TestContext.Current.CancellationToken;
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        foreach (var line in input)
        {
            await process.StandardInput.WriteLineAsync(line.AsMemory(), cancellation);
        }

        process.StandardInput.Close();
        await process.WaitForExitAsync(cancellation);
        return (process.ExitCode, await output);
    }
}
