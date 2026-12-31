namespace FloorZero.Core.Guarding;

internal static class ToolNames
{
    private static readonly HashSet<string> Writing = ["Write", "Edit", "MultiEdit", "NotebookEdit"];

    // built-in tools an agent may use, exact spelling
    private static readonly HashSet<string> Released =
    [
        .. Writing,
        "Agent", "Task", "Bash", "BashOutput", "KillShell", "TaskOutput", "TaskStop",
        "TaskCreate", "TaskUpdate", "TaskList", "TaskGet", "TodoWrite",
        "Read", "NotebookRead", "LS", "Glob", "Grep", "LSP",
        "WebFetch", "WebSearch", "ToolSearch", "ListMcpResourcesTool", "ReadMcpResourceTool",
        "PowerShell",
    ];

    public static IReadOnlyCollection<string> ReleasedTools => Released;

    public static bool StartsAgent(string tool) => tool is "Agent" or "Task";

    public static bool Writes(string tool) => Writing.Contains(tool);

    public static bool IsReleased(string tool) => Released.Contains(tool) || McpToolName.TryParse(tool, out _);
}
