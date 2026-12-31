using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace FloorZero.ClaudeExperiments;

internal sealed class ClaudeSession : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    private readonly Process _process;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Channel<JsonNode> _frames = Channel.CreateUnbounded<JsonNode>();
    private readonly StreamWriter _recording;
    private readonly StreamWriter _timeline;
    private readonly Task _readers;
    private readonly string _recordingPath;
    private decimal? _costUsd;

    private ClaudeSession(Process process, string recordingPath)
    {
        _process = process;
        _recordingPath = recordingPath;
        _recording = new StreamWriter(recordingPath) { AutoFlush = true };
        _timeline = new StreamWriter(Path.ChangeExtension(recordingPath, ".timeline.log")) { AutoFlush = true };
        _readers = Task.WhenAll(ReadFramesAsync(), ReadErrorsAsync());
    }

    public static ClaudeSession Start(Workspace workspace, ClaudeOptions options)
    {
        Spending.EnsureAllowed();
        var start = new ProcessStartInfo("claude", options.ToArguments())
        {
            WorkingDirectory = workspace.Repo,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
        };
        ClaudeEnvironment.Apply(start.Environment);
        return new ClaudeSession(Process.Start(start)!, workspace.InLogs("stdout.jsonl"));
    }

    public async Task SendAsync(JsonObject frame)
    {
        var line = frame.ToJsonString();
        Log("in ", line);
        await _process.StandardInput.WriteLineAsync(line);
        await _process.StandardInput.FlushAsync();
    }

    public async Task<JsonNode?> WaitForAsync(Func<JsonNode, bool> matches)
    {
        using var timeout = new CancellationTokenSource(Patience);
        await foreach (var frame in _frames.Reader.ReadAllAsync(timeout.Token))
        {
            if (matches(frame)) return frame;
        }

        return null;
    }

    public Task<JsonNode?> WaitForResultAsync() => WaitForAsync(frame => (string?)frame["type"] == "result");

    public Task<JsonNode?> WaitForToolUseAsync() => WaitForAsync(frame =>
        (string?)frame["type"] == "assistant"
        && frame["message"]!["content"]!.AsArray().Any(block => (string?)block!["type"] == "tool_use"));

    private async Task KillAsync()
    {
        Log("run", "kill");
        _process.Kill(entireProcessTree: true);
        await _process.WaitForExitAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            Log("run", "close stdin");
            _process.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                await _process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                await KillAsync();
            }
        }

        await _readers;
        Log("run", $"exit code {_process.ExitCode}");
        Spending.Record(_recordingPath, _costUsd);
        await _recording.DisposeAsync();
        await _timeline.DisposeAsync();
        _process.Dispose();
    }

    private async Task ReadFramesAsync()
    {
        try
        {
            while (await _process.StandardOutput.ReadLineAsync() is { } line)
            {
                Log("out", line);
                await _recording.WriteLineAsync(line);
                if (Parse(line) is { } frame) Handle(frame, line);
            }
        }
        finally
        {
            _frames.Writer.Complete();
        }
    }

    private JsonNode? Parse(string line)
    {
        try
        {
            return JsonNode.Parse(line);
        }
        catch (JsonException exception)
        {
            Log("run", $"no json: {exception.Message}");
            return null;
        }
    }

    private void Handle(JsonNode frame, string line)
    {
        if ((string?)frame["type"] == "result") _costUsd = (decimal?)frame["total_cost_usd"];
        if (Spending.IsBeyondPlan(frame))
        {
            Spending.StopAll(line);
            _process.Kill(entireProcessTree: true);
        }

        _frames.Writer.TryWrite(frame);
    }

    private async Task ReadErrorsAsync()
    {
        while (await _process.StandardError.ReadLineAsync() is { } line) Log("err", line);
    }

    private void Log(string direction, string text)
    {
        lock (_timeline) _timeline.WriteLine($"{_clock.ElapsedMilliseconds,7} {direction} {text}");
    }
}
