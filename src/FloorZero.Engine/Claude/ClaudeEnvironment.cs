using FloorZero.Core;

namespace FloorZero.Engine.Claude;

public static class ClaudeEnvironment
{
    public const string ApiKeyVariable = "ANTHROPIC_API_KEY";

    private const string GitBashVariable = "CLAUDE_CODE_GIT_BASH_PATH";

    public const int MinInheritedLength = 16;

    private static readonly string[] SecretNameParts = ["TOKEN", "KEY", "SECRET", "PASSWORD"];

    public static bool IsApiKeyVariable(string name) => name.Equals(ApiKeyVariable, StringComparison.OrdinalIgnoreCase);

    public static void Apply(IDictionary<string, string?> environment, ClaudeLaunch launch)
    {
        foreach (var name in environment.Keys.Where(IsRemoved).ToList())
        {
            environment.Remove(name);
        }

        GitEnvironment.RemoveInherited(environment);
        SetIfPresent(environment, "CLAUDE_CONFIG_DIR", launch.ConfigDirectory);
        SetIfPresent(environment, ApiKeyVariable, launch.ApiKey);
        foreach (var (name, value) in launch.Environment)
        {
            environment[name] = value;
        }

        if (OperatingSystem.IsWindows()) environment["CLAUDE_CODE_USE_POWERSHELL_TOOL"] = "1";
        SetUnlessNamed(environment, launch, "MSBUILDDISABLENODEREUSE", "1");
        SetUnlessNamed(environment, launch, "UseSharedCompilation", "false");
        environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = "1";
        environment["DISABLE_AUTOUPDATER"] = "1";
        environment["FLOORZERO_HOME"] = FloorZeroPaths.Home;
    }

    // Inherited values count only from the length on that no number or switch reaches
    public static IReadOnlyList<string> SecretValues(ClaudeLaunch launch, IEnumerable<KeyValuePair<string, string?>> environment, int minLaunchLength = 0) =>
    [
        .. Named(launch.Environment.Select(pair => (pair.Key, (string?)pair.Value)), minLaunchLength)
            .Union(Named(environment.Select(pair => (pair.Key, pair.Value)), MinInheritedLength)),
        .. launch.ApiKey is null ? [] : new[] { launch.ApiKey },
    ];

    private static IEnumerable<string> Named(IEnumerable<(string Name, string? Value)> variables, int minLength) =>
        variables
            .Where(variable => SecretNameParts.Any(part => variable.Name.Contains(part, StringComparison.OrdinalIgnoreCase)))
            .Select(variable => variable.Value)
            .OfType<string>()
            .Where(value => value.Length >= minLength);

    // A shared build server would end with the session that started it
    private static void SetUnlessNamed(IDictionary<string, string?> environment, ClaudeLaunch launch, string name, string value)
    {
        if (!launch.Environment.Keys.Any(key => key.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            environment[name] = value;
        }
    }

    private static void SetIfPresent(IDictionary<string, string?> environment, string name, string? value)
    {
        if (value is not null)
        {
            environment[name] = value;
        }
    }

    private static bool IsRemoved(string name) =>
        !name.Equals(GitBashVariable, StringComparison.OrdinalIgnoreCase) && ControlVariables.SteersSession(name);
}
