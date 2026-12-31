using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace FloorZero.Engine.Claude;

public static class ClaudeStartInfo
{
    private static readonly UTF8Encoding Utf8 = new(false);

    private static readonly string[] FixedArguments =
    [
        "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--include-partial-messages",
        "--replay-user-messages", "--permission-mode", "manual", "--permission-prompts", "none",
        // The guard reads PowerShell on Windows only
        .. OperatingSystem.IsWindows() ? Array.Empty<string>() : ["--disallowedTools", "PowerShell"],
        "--setting-sources", "project", "--strict-mcp-config",
    ];

    public static ProcessStartInfo Create(ClaudeLaunch launch)
    {
        if (launch.Environment.Keys.Any(ClaudeEnvironment.IsApiKeyVariable))
        {
            throw new ArgumentException($"{ClaudeEnvironment.ApiKeyVariable} must be set through ApiKey", nameof(launch));
        }

        if (OperatingSystem.IsWindows() && !launch.Executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            // cmd.exe would parse the arguments again and cut multi-line settings
            throw new ArgumentException($"The executable must be an .exe file on Windows: {launch.Executable}", nameof(launch));
        }

        var settings = GuardSettings.Create(launch.GuardProgram);
        var info = new ProcessStartInfo(launch.Executable)
        {
            WorkingDirectory = launch.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        AddArguments(info, launch, settings);
        ClaudeEnvironment.Apply(info.Environment, launch);
        if (OperatingSystem.IsWindows())
        {
            // Job object on Windows. Linux would signal on exit of the starting thread, not of the host
            info.KillOnParentExit = true;
        }

        return info;
    }

    private static void AddArguments(ProcessStartInfo info, ClaudeLaunch launch, string settings)
    {
        foreach (var argument in FixedArguments)
        {
            info.ArgumentList.Add(argument);
        }

        AddOption(info, "--model", launch.Model);
        AddOption(info, "--resume", launch.ResumeFrom);
        AddOption(info, "--append-system-prompt-file", launch.RolePromptFile);
        AddOption(info, "--mcp-config", launch.McpConfigFile);
        AddOption(info, "--settings", settings);
        AddOption(info, "--max-budget-usd", launch.MaxBudgetUsd?.ToString(CultureInfo.InvariantCulture));
    }

    private static void AddOption(ProcessStartInfo info, string name, string? value)
    {
        if (value is not null)
        {
            if (value.StartsWith('-'))
            {
                throw new ArgumentException($"The value of {name} must not start with '-'", nameof(value));
            }

            info.ArgumentList.Add(name);
            info.ArgumentList.Add(value);
        }
    }
}
