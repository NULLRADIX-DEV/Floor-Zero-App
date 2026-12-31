using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FloorZero.Core.Guarding;

namespace FloorZero.Engine;

public sealed class PowerShellReader(string program, TimeSpan? limit = null)
{
    private const int MaxOutput = 4 * 1024 * 1024;
    private const string Hint = "PowerShell konnte den Befehl nicht lesen, benutze das Bash-Werkzeug";
    private static readonly string[] RuntimeSettings = ["DOTNET_", "COMPlus_", "CORECLR_"];
    private readonly TimeSpan _limit = limit ?? TimeSpan.FromSeconds(5);

    public async Task<PowerShellReading> ReadAsync(string text, CancellationToken ct)
    {
        if (text.Length > ShellLimits.MaxText) return PowerShellReading.Unreadable(Hint);
        using var time = CancellationTokenSource.CreateLinkedTokenSource(ct);
        time.CancelAfter(_limit);
        try
        {
            var result = await ProcessRun.RunAsync(StartInfo(), text, time.Token, MaxOutput);
            var reading = result.ExitCode == 0 ? JsonSerializer.Deserialize<PowerShellReading>(result.Output, PowerShellReading.Json) : null;
            return reading ?? PowerShellReading.Unreadable(Hint);
        }
        catch (Exception e) when (e is JsonException or OutputTooLargeException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return PowerShellReading.Unreadable(Hint);
        }
    }

    internal ProcessStartInfo StartInfo()
    {
        var info = new ProcessStartInfo(program)
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(program))!,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var name in info.Environment.Keys.Where(IsRemoved).ToList()) info.Environment.Remove(name);
        info.Environment["DOTNET_GCHeapHardLimit"] = "0x10000000";
        info.Environment["POWERSHELL_TELEMETRY_OPTOUT"] = "1";
        return info;
    }

    // Modules and runtime switches of the user stay outside
    private static bool IsRemoved(string name) =>
        name.Equals("PSModulePath", StringComparison.OrdinalIgnoreCase)
        || RuntimeSettings.Any(start => name.StartsWith(start, StringComparison.OrdinalIgnoreCase))
        && !name.StartsWith("DOTNET_ROOT", StringComparison.OrdinalIgnoreCase);
}
