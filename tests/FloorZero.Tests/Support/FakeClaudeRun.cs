using System.Diagnostics;
using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Support;

public sealed class FakeClaudeRun : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly TempFolder _folder = new();
    private readonly List<ClaudeSession> _sessions = [];

    public string Folder => _folder.Path;

    public string LogPath => Path.Combine(Folder, "log.jsonl");

    public string ScriptPath => Path.Combine(Folder, "script.jsonl");

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            await session.DisposeAsync();
        }

        KillSpawnedChildren();
        await DeleteFolderAsync();
    }

    public void WriteScript(params string[] instructions) => File.WriteAllLines(ScriptPath, instructions);

    public ClaudeLaunch Launch() => new(FakeClaude.Path, AppContext.BaseDirectory, "haiku", GuardProgram.Path)
    {
        Environment = new Dictionary<string, string>
        {
            ["FAKE_CLAUDE_LOG"] = LogPath,
            ["FAKE_CLAUDE_SCRIPT"] = ScriptPath,
        },
    };

    public async Task<ClaudeSession> StartAsync(ClaudeLaunch? launch = null)
    {
        var session = await ClaudeSession.StartAsync(launch ?? Launch(), TestContext.Current.CancellationToken);
        _sessions.Add(session);
        return session;
    }

    public async Task<ClaudeSession> StartAsync(params string[] script)
    {
        WriteScript(script);
        return await StartAsync();
    }

    public async Task<JsonElement> StartEntryAsync() =>
        (await FakeClaudeLog.WaitForAsync(LogPath, log => log.Any(entry => entry.HasKind("start")), TestContext.Current.CancellationToken))[0];

    public async Task<List<string>> ArgumentsAsync() =>
        (await StartEntryAsync()).GetProperty("args").EnumerateArray().Select(item => item.GetString()!).ToList();

    public async Task<Process> WaitForChildAsync()
    {
        var log = await FakeClaudeLog.WaitForAsync(LogPath, entries => entries.Any(entry => entry.HasKind("child")), TestContext.Current.CancellationToken);
        return Process.GetProcessById(log.Single(entry => entry.HasKind("child")).GetProperty("pid").GetInt32());
    }

    public static async Task<List<ClaudeEvent>> ReadUntilAsync<T>(ClaudeSession session) where T : ClaudeEvent
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Timeout);
        var events = new List<ClaudeEvent>();
        await foreach (var claudeEvent in session.Events.ReadAllAsync(timeout.Token))
        {
            events.Add(claudeEvent);
            if (claudeEvent is T)
            {
                break;
            }
        }

        return events;
    }

    public static Task<List<ClaudeEvent>> ReadAllAsync(ClaudeSession session) => ReadUntilAsync<NeverEvent>(session);

    // Windows releases the files of a finished process a moment later
    private async Task DeleteFolderAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                _folder.Dispose();
                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (IOException) when (attempt < 10)
            {
                await Task.Delay(100);
            }
        }
    }

    private void KillSpawnedChildren()
    {
        foreach (var entry in FakeClaudeLog.Read(LogPath).Where(entry => entry.HasKind("child")))
        {
            try
            {
                using var child = Process.GetProcessById(entry.GetProperty("pid").GetInt32());
                if (child.ProcessName == System.IO.Path.GetFileNameWithoutExtension(FakeClaude.Path))
                {
                    child.Kill();
                }
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
            }
        }
    }

    private sealed record NeverEvent : ClaudeEvent;
}
