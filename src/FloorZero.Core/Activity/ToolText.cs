using FloorZero.Core.Guarding;
using static FloorZero.Core.Activity.Told;

namespace FloorZero.Core.Activity;

// A call is stored before the guard decides, so what it may refuse is only an attempt
internal static class ToolText
{
    private const int CommandLength = 80;
    private const string OwnServer = "floorzero";

    public static Activity Of(string tool, ToolInput input) => tool switch
    {
        "Read" => Searching(Wish("Will", FileName(input.Whole("file_path")), "eine Datei", "lesen")),
        "NotebookRead" => Searching(Wish("Will", FileName(input.Whole("notebook_path")), "eine Datei", "lesen")),
        "Write" => Writing(Wish("Will", FileName(input.Whole("file_path")), "eine Datei", "schreiben")),
        "Edit" or "MultiEdit" => Writing(Wish("Will", FileName(input.Whole("file_path")), "eine Datei", "ändern")),
        "NotebookEdit" => Writing(Wish("Will", FileName(input.Whole("notebook_path")), "eine Datei", "ändern")),
        "Glob" => Searching(Quoted("Will nach", Line(BelowFixedFolders(input.Text("pattern"))), "Will etwas suchen")),
        "Grep" => Searching(Quoted("Will nach", Line(input.Text("pattern")), "Will etwas suchen")),
        "LS" => Searching("Will sich einen Ordner ansehen"),
        "LSP" => Searching("Will im Code suchen"),
        "ToolSearch" => Searching("Sucht ein passendes Werkzeug"),
        "WebSearch" => Searching(Quoted("Will im Netz nach", Line(input.Text("query")), "Will im Netz suchen")),
        "WebFetch" => Searching(Wish("Will", Line(Host(input.Whole("url"))), "eine Seite", "lesen")),
        "ListMcpResourcesTool" or "ReadMcpResourceTool" => Searching("Will in angebundene Quellen schauen"),
        _ when ShellTools.Contains(tool) => Running(
            TextLine.First(input.Text(ShellTools.Command), CommandLength, LineKind.Command) is { } command
                ? $"Will ausführen: {command}"
                : "Will einen Befehl ausführen"),
        "BashOutput" => Running("Schaut nach einem laufenden Befehl"),
        "KillShell" => Running("Will einen laufenden Befehl beenden"),
        "TaskOutput" => Running("Schaut nach einem laufenden Schritt"),
        "TaskStop" => Running("Will einen laufenden Schritt beenden"),
        "Agent" or "Task" => Running(After("Will sich Hilfe holen", Line(input.Text("description")))),
        "TaskCreate" or "TaskUpdate" or "TaskList" or "TaskGet" or "TodoWrite" => Thinking("Ordnet die nächsten Schritte"),
        "Skill" => Running(Line(input.Whole("skill")) is { } skill ? $"Will den Skill {skill} benutzen" : "Will einen Skill benutzen"),
        _ when McpToolName.TryParse(tool, out var mcp) => Mcp(mcp, input),
        _ => Running(Line(tool) is { } name ? $"Will das Werkzeug {name} benutzen" : "Will ein Werkzeug benutzen"),
    };

    // Null when the call has no name
    public static string? Name(string tool) =>
        Line(!McpToolName.TryParse(tool, out var mcp) ? tool : mcp.Server == OwnServer ? mcp.Tool : mcp.Server);

    private static Activity Mcp(McpToolName mcp, ToolInput input) => (mcp.Server, mcp.Tool) switch
    {
        (OwnServer, "delegate") => Talking(Delegation(Line(input.Whole("person")), Line(input.Text("title")))),
        (OwnServer, "message") => Talking(Message(Line(input.Whole("to")), Line(input.Text("text"), LineKind.Prose))),
        (OwnServer, "report") => Talking(Report(input.Whole("state"), Line(input.Text("text"), LineKind.Prose))),
        (OwnServer, "ask_ceo") => Waiting(Line(input.Text("question"), LineKind.Prose) is { } question
            ? $"Will dich fragen: {question}"
            : "Will dich etwas fragen"),
        (OwnServer, "plan") => Planning("Will am Plan arbeiten"),
        (OwnServer, "show") => Talking(Wish("Will dir", Line(input.Text("title")), "etwas", "zeigen")),
        (OwnServer, "memory") => Searching("Will mit dem Memory arbeiten"),
        _ => Running(Wish("Will", Line(mcp.Server), "ein Werkzeug", "benutzen")),
    };

    private static string Delegation(string? person, string? title) =>
        After(person is null ? "Will einen Auftrag geben" : $"Will {person} einen Auftrag geben", title);

    private static string Message(string? to, string? text) =>
        After(to is null ? "Will eine Nachricht schreiben" : $"Will {to} schreiben", text);

    private static string Report(string? state, string? text) => state switch
    {
        "done" => After("Will fertig melden", text),
        "blocked" => After("Will melden, dass es nicht weitergeht", text),
        "passed" => After("Will melden, dass alles gut ist", text),
        "changes" => After("Will melden, dass noch etwas fehlt", text),
        _ => text is null ? "Will etwas melden" : $"Will melden: {text}",
    };

    private static string Wish(string start, string? what, string otherwise, string verb) => $"{start} {what ?? otherwise} {verb}";

    private static string Quoted(string start, string? what, string otherwise) => what is null ? otherwise : $"{start} „{what}“ suchen";

    private static string? FileName(string? path) => Line(path?.TrimEnd('/', '\\').Split('/', '\\')[^1]);

    // A search pattern may start with the folders of this PC
    private static string? BelowFixedFolders(string? pattern)
    {
        if (pattern is null) return null;

        var parts = pattern.Split('/', '\\');
        var wild = Array.FindIndex(parts, part => part.AsSpan().IndexOfAny("*?[{") >= 0);
        return wild == 0 ? pattern : string.Join('/', parts[(wild < 0 ? parts.Length - 1 : wild)..]);
    }

    private static string? Host(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address) && address.Host.Length > 0 ? address.Host : null;
}
