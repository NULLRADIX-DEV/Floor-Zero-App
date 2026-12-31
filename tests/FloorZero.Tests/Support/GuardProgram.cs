using System.Diagnostics;
using System.Text;

namespace FloorZero.Tests.Support;

public sealed record GuardRunResult(int ExitCode, string Output, string Error, TimeSpan Elapsed);

public static class GuardProgram
{
    public const string Before = "PreToolUse";
    public const string Permission = "PermissionRequest";

    public static string HookInput { get; } = Input(Before);

    public static string Input(string stage, string tool = "Bash") =>
        $$"""{"session_id":"claude-1","hook_event_name":"{{stage}}","tool_use_id":"toolu_1","tool_name":"{{tool}}","tool_input":{"command":"ls"},"cwd":"/work"}""";

    public static string Path { get; } = BuiltProgram.Path("FloorZero.Guard");

    public static Dictionary<string, string?> Environment(string url, string token = "token-1") => new()
    {
        ["FLOORZERO_GUARD_URL"] = url,
        ["FLOORZERO_GUARD_TOKEN"] = token,
    };

    public static async Task<GuardRunResult> RunAsync(string input, IReadOnlyDictionary<string, string?> environment) =>
        await RunAsync(Start(environment), input);

    public static async Task<GuardRunResult> RunAsync(ProcessStartInfo info, string input, bool closeInput = true, bool readOutput = true)
    {
        var clock = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(40));
        using var process = Process.Start(info)!;
        if (!readOutput) process.StandardOutput.Close();
        var output = readOutput ? process.StandardOutput.ReadToEndAsync(timeout.Token) : Task.FromResult(string.Empty);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        await WriteInputAsync(process, input, closeInput);
        await process.WaitForExitAsync(timeout.Token);
        return new GuardRunResult(process.ExitCode, await output, await error, clock.Elapsed);
    }

    public static ProcessStartInfo Start(IReadOnlyDictionary<string, string?> environment)
    {
        var info = new ProcessStartInfo(Path)
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        Prepare(info, environment);
        return info;
    }

    public static void Prepare(ProcessStartInfo info, IReadOnlyDictionary<string, string?> environment)
    {
        foreach (var name in info.Environment.Keys.Where(name => name.StartsWith("FLOORZERO_GUARD_", StringComparison.Ordinal)).ToList())
        {
            info.Environment.Remove(name);
        }

        foreach (var (name, value) in environment)
        {
            info.Environment[name] = value;
        }
    }

    // The program may exit on a missing variable before it reads its input
    private static async Task WriteInputAsync(Process process, string input, bool close)
    {
        try
        {
            await process.StandardInput.WriteAsync(input);
            await process.StandardInput.FlushAsync();
            if (close) process.StandardInput.Close();
        }
        catch (IOException)
        {
        }
    }

    public static int FreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
