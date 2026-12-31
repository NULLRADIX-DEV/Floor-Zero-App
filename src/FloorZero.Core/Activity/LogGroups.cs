namespace FloorZero.Core.Activity;

// Tools not listed here are work, other events not listed here are details
public static class LogGroups
{
    public const string ToolKind = "tool";

    // Tool names count as written, as in the database
    public static IReadOnlyDictionary<string, LogGroup> Tools { get; } = Map(StringComparer.Ordinal,
        (LogGroup.Messages, ["mcp__floorzero__delegate", "mcp__floorzero__message", "mcp__floorzero__report", "mcp__floorzero__show"]),
        (LogGroup.Archive, ["Read", "NotebookRead", "LS", "Glob", "Grep", "LSP", "ToolSearch", "WebSearch", "WebFetch",
            "ListMcpResourcesTool", "ReadMcpResourceTool", "mcp__floorzero__memory"]),
        (LogGroup.Decisions, ["mcp__floorzero__ask_ceo", "mcp__floorzero__plan"]));

    public static IReadOnlyDictionary<string, LogGroup> Kinds { get; } = Map(StringComparer.OrdinalIgnoreCase,
        (LogGroup.Messages, ["text"]),
        (LogGroup.Trouble, ["tool_error", "tool_denied", "turn_error", "limit_reached", "limit_extra", "broken", "account", "error"]));

    public static IReadOnlyDictionary<string, LogGroup> KindPrefixes { get; } = Map(StringComparer.OrdinalIgnoreCase, (LogGroup.Decisions, ["question.", "approval."]));

    public static LogGroup Of(string kind, string summary)
    {
        if (kind.Equals(ToolKind, StringComparison.OrdinalIgnoreCase)) return Tools.GetValueOrDefault(summary, LogGroup.Work);
        if (Kinds.TryGetValue(kind, out var group)) return group;

        var prefix = KindPrefixes.Keys.FirstOrDefault(start => kind.StartsWith(start, StringComparison.OrdinalIgnoreCase));
        return prefix is null ? LogGroup.Details : KindPrefixes[prefix];
    }

    private static Dictionary<string, LogGroup> Map(StringComparer names, params (LogGroup Group, string[] Names)[] entries) =>
        entries.SelectMany(entry => entry.Names, (entry, name) => (name, entry.Group))
            .ToDictionary(pair => pair.name, pair => pair.Group, names);
}
