using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.PowerShell;

namespace FloorZero.Tests.Support;

public sealed class GuardWorld : IDisposable
{
    public GuardWorld() => Directory.CreateDirectory(Work);

    public string Root { get; } = Path.Combine(AppContext.BaseDirectory, "guard-worlds", Guid.NewGuid().ToString("N")[..8]);

    public string Work => Path.Combine(Root, "work");

    public string Extra => Path.Combine(Root, "extra");

    public string Blocked => Path.Combine(Root, "blocked");

    public string BlockedSibling => Blocked + "2";

    public string Protected => Path.Combine(Root, "guard");

    public string Outside => Path.Combine(Root, "outside");

    public string HomeName { get; } = "fz-blocked-" + Guid.NewGuid().ToString("N")[..8];

    public string HomeBlocked => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), HomeName);

    public string Temp => Path.GetTempPath();

    public GuardScope Scope(bool planPending = false, string? reviewedCommit = "reviewed1") =>
        new(Work, [Extra], [Blocked, HomeBlocked], ["blocked.contoso.test", "git.blocked.test"], [Protected], planPending, reviewedCommit)
        {
            BlockedServers = ["blocked"],
            PublishServers = ["cliphub", "filmhub"],
            PublishPrograms = ["cliphub", "clip-kit", "clipkit"],
        };

    public GuardDecision Decide(string tool, string argument, GuardScope? scope = null) =>
        GuardPolicy.Decide(Request(tool, argument), scope ?? Scope());

    public ToolRequest Request(string tool, string argument)
    {
        if (argument.StartsWith("{\"", StringComparison.Ordinal))
            return new ToolRequest("s1", tool, JsonDocument.Parse(Expand(argument, forwardSlashes: true)).RootElement.Clone(), Work);

        var text = Expand(argument, forwardSlashes: tool == "Bash");
        object input = tool switch
        {
            "Bash" => new { command = text },
            "PowerShell" => new { command = text },
            "Read" or "Write" or "Edit" or "MultiEdit" => new { file_path = text },
            "NotebookEdit" => new { notebook_path = text },
            "Glob" => new { pattern = text },
            "Grep" => new { pattern = "x", path = text },
            "WebFetch" => new { url = text },
            _ => new { },
        };
        return new ToolRequest("s1", tool, JsonSerializer.SerializeToElement(input), Work)
        {
            PowerShell = tool == "PowerShell" ? ScriptText.Read(text) : null,
        };
    }

    public string Expand(string text, bool forwardSlashes = false)
    {
        var result = text;
        foreach (var (name, path) in Folders())
        {
            result = result.Replace("{" + name + ":g}", GitBashSpelling(path)).Replace("{" + name + "}", path);
        }

        result = result.Replace("{temp}", Temp).Replace("{homename}", HomeName);
        return forwardSlashes ? result.Replace('\\', '/') : result;
    }

    public void Dispose()
    {
        if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
    }

    private IEnumerable<(string Name, string Path)> Folders() =>
    [
        ("blocked2", BlockedSibling), ("blocked", Blocked), ("protected", Protected), ("extra", Extra),
        ("outside", Outside), ("work", Work), ("root", Root),
    ];

    private static string GitBashSpelling(string path) =>
        OperatingSystem.IsWindows() ? "/" + char.ToLowerInvariant(path[0]) + path[2..].Replace('\\', '/') : path;
}
