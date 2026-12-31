namespace FloorZero.Core.Guarding;

public sealed record ToolActions(
    IReadOnlyList<ShellCall> Calls,
    IReadOnlyList<TouchedPath> Paths,
    IReadOnlyList<string> Hosts,
    McpToolName? Mcp,
    IReadOnlyList<string> Unclear,
    IReadOnlyList<string> Texts,
    bool Indirect,
    IReadOnlyList<GitCommand> Git,
    IReadOnlyList<GhCommand> Gh,
    IReadOnlyList<DockerCommand> Docker,
    bool ClaudeWeakened,
    bool HasStale,
    LinkCache Links,
    PowerShellUse? PowerShell)
{
    // Program text that another server is given to run
    public IReadOnlyList<string> Code { get; init; } = [];
}
