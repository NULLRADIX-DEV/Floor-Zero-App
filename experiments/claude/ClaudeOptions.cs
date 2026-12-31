namespace FloorZero.ClaudeExperiments;

internal sealed record ClaudeOptions(string Settings)
{
    public IEnumerable<string> ToArguments() =>
    [
        "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose",
        "--include-partial-messages", "--replay-user-messages",
        "--model", "haiku", "--max-budget-usd", "0.50",
        "--setting-sources", "project", "--strict-mcp-config",
        "--permission-mode", "manual", "--permission-prompts", "none",
        "--settings", Settings,
    ];
}
