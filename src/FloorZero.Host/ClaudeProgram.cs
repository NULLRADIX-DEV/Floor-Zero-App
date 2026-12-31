using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using FloorZero.Engine;
using FloorZero.Engine.Claude;

namespace FloorZero.Host;

public static partial class ClaudeProgram
{
    public const string TestedVersion = "2.1.353";

    private static readonly TimeSpan VersionTimeout = TimeSpan.FromSeconds(20);

    public static string Find() => Find(
        Environment.GetEnvironmentVariable("PATH"),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify));

    public static string Find(string? searchPath, string userProfile)
    {
        var folders = ProgramSearch.Folders(searchPath, Path.Combine(userProfile, ".local", "bin"));

        var name = OperatingSystem.IsWindows() ? "claude.exe" : "claude";
        if (ProgramSearch.FirstFile(folders, name) is { } program)
        {
            return program;
        }

        if (OperatingSystem.IsWindows() && (ProgramSearch.FirstFile(folders, "claude.cmd") ?? ProgramSearch.FirstFile(folders, "claude.bat")) is { } script)
        {
            throw new HostException(
                $"{script} geht nicht, Floor Zero braucht claude.exe. Bitte die native Version von Claude Code installieren.");
        }

        throw new HostException("Claude Code wurde nicht gefunden. Bitte die native Version von Claude Code installieren.");
    }

    // Returns a warning, null for the tested version
    public static async Task<string?> VersionAsync(string executable, CancellationToken ct, TimeSpan? timeout = null)
    {
        var output = await ReadVersionAsync(executable, timeout ?? VersionTimeout, ct);
        return VersionPattern().Match(output ?? "") switch
        {
            { Success: false } => $"Die Version von Claude Code ließ sich nicht lesen. Getestet ist {TestedVersion}.",
            { Value: TestedVersion } => null,
            var match => $"Claude Code {match.Value} ist nicht die getestete Version {TestedVersion}.",
        };
    }

    private static async Task<string?> ReadVersionAsync(string executable, TimeSpan timeout, CancellationToken ct)
    {
        var info = new ProcessStartInfo(executable)
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add("--version");
        // Only the environment rules count here, no session starts
        ClaudeEnvironment.Apply(info.Environment, new ClaudeLaunch(executable, Environment.CurrentDirectory, "", ""));

        Process process;
        try
        {
            process = Process.Start(info)!;
        }
        catch (Win32Exception)
        {
            return null;
        }

        using (process)
        {
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
            try
            {
                await Task.WhenAll(process.WaitForExitAsync(CancellationToken.None), output, error).WaitAsync(timeout, ct);
                return await output;
            }
            catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                ct.ThrowIfCancellationRequested();
                return null;
            }
        }
    }

    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionPattern();
}
