namespace FloorZero.ClaudeExperiments;

internal static class ClaudeEnvironment
{
    private static readonly string[] InheritedPrefixes = ["CLAUDE", "ANTHROPIC"];

    public static void Apply(IDictionary<string, string?> environment)
    {
        var removed = environment.Keys.Where(name =>
            InheritedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
        foreach (var name in removed.ToList()) environment.Remove(name);

        environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = "1";
        environment["DISABLE_AUTOUPDATER"] = "1";
    }
}
