using System.Diagnostics.CodeAnalysis;

namespace FloorZero.Core.Guarding;

public sealed record McpToolName(string Server, string Tool)
{
    private const string Prefix = "mcp__";

    public string Full => $"{Server}__{Tool}";

    public static McpToolName ForServer(string server) => new(server.ToLowerInvariant(), string.Empty);

    public static bool TryParse(string name, [NotNullWhen(true)] out McpToolName? mcp)
    {
        mcp = null;
        if (!name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var rest = name[Prefix.Length..].ToLowerInvariant();
        var split = rest.IndexOf("__", StringComparison.Ordinal);
        mcp = split < 0 ? new McpToolName(rest, string.Empty) : new McpToolName(rest[..split], rest[(split + 2)..]);
        return true;
    }
}
