using System.Text.Json;

namespace FloorZero.Engine.Claude;

// The text is built here and never read from a file
public static class GuardSettings
{
    public static string Create(string guardProgram)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(guardProgram);
        var command = $"\"{ShellPath(guardProgram)}\"";
        var hooks = new[]
        {
            new { matcher = "*", hooks = new[] { new { type = "command", command, shell = "bash", timeout = 30, onFailure = "block" } } },
        };
        // Both hold whatever a repo says
        return JsonSerializer.Serialize(new
        {
            disableAllHooks = false,
            disableSkillShellExecution = true,
            hooks = new { PreToolUse = hooks, PermissionRequest = hooks },
        });
    }

    // The hook command runs in bash, on Windows in Git Bash
    private static string ShellPath(string program)
    {
        var path = OperatingSystem.IsWindows() ? program.Replace('\\', '/') : program;
        return Path.IsPathFullyQualified(program) && !path.Any(c => c is '"' or '\'' or '$' or '`' or '\\' || char.IsControl(c))
            ? path
            : throw new ArgumentException("The guard program needs a full path without quotes, $, backticks and line breaks.", nameof(program));
    }
}
