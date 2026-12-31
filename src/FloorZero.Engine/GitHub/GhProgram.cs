using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace FloorZero.Engine.GitHub;

public sealed class GhException(string message) : Exception(message);

public delegate Task<ProcessOutput> GhRunner(IReadOnlyList<string> arguments, CancellationToken ct);

public sealed class GhProgram(string program, TimeSpan? limit = null)
{
    // A chosen repo or host, and colours that would spoil the JSON
    private static readonly string[] Removed = ["GH_REPO", "GH_HOST", "CLICOLOR_FORCE", "GH_FORCE_TTY"];

    private readonly TimeSpan _limit = limit ?? TimeSpan.FromSeconds(60);

    public static string Find() => Find(Environment.GetEnvironmentVariable("PATH"));

    public static string Find(string? searchPath) =>
        ProgramSearch.FirstFile(ProgramSearch.Folders(searchPath), OperatingSystem.IsWindows() ? "gh.exe" : "gh")
        ?? throw new GhException("Die GitHub CLI (gh) wurde nicht gefunden. Bitte installieren und mit gh auth login anmelden.");

    public async Task<ProcessOutput> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        using var time = CancellationTokenSource.CreateLinkedTokenSource(ct);
        time.CancelAfter(_limit);
        try
        {
            return await ProcessRun.RunAsync(StartInfo(arguments), null, time.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new GhException($"gh hat nach {_limit.TotalSeconds:0} Sekunden nicht geantwortet. Bitte prüfe die Verbindung zu GitHub.");
        }
        catch (Win32Exception)
        {
            throw new GhException("gh ließ sich nicht starten. Bitte prüfe die Installation der GitHub CLI.");
        }
    }

    internal ProcessStartInfo StartInfo(IReadOnlyList<string> arguments)
    {
        var info = new ProcessStartInfo(program)
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(program))!,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        foreach (var name in Removed)
        {
            info.Environment.Remove(name);
        }

        info.Environment["NO_COLOR"] = "1";
        info.Environment["GH_PROMPT_DISABLED"] = "1";
        return info;
    }
}
