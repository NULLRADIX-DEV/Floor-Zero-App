using System.Runtime.CompilerServices;
using System.Text.Json;

namespace FloorZero.Core.Guarding;

public static class ToolInspector
{
    private const int MaxJsonNodes = 5000;
    private static readonly string[] PathKeys = ["path", "file", "folder", "dir", "source", "destination", "target", "cwd", "root", "src", "input", "output", "location", "workspace"];
    private static readonly string[] AddressKeys = ["url", "uri", "host", "endpoint", "address", "link", "domain", "server", "origin", "proxy", "remote"];
    private static readonly string[] ShellKeys = ["command", "commands", "cmd", "script"];
    private static readonly ConditionalWeakTable<ToolRequest, ToolActions> Cache = new();

    public static ToolActions Inspect(ToolRequest request) => Cache.GetValue(request, Build);

    private static ToolActions Build(ToolRequest request)
    {
        var input = request.Input;
        if (input.ValueKind != JsonValueKind.Object) throw new InvalidToolInputException("tool input is not an object");
        var folder = string.IsNullOrWhiteSpace(request.WorkingDirectory) ? null : GuardPath.Normalize(request.WorkingDirectory);
        var findings = new ShellFindings();
        var paths = new PathCollector(findings);
        var hosts = new List<string>();
        PowerShellUse? powerShell = null;

        switch (request.Tool)
        {
            case "Bash":
                ShellAnalyzer.Run(Text(input, "command", required: true)!, folder, remote: false, depth: 0, findings);
                break;
            case "PowerShell":
                powerShell = PowerShellInspector.Inspect(request.PowerShell, Text(input, "command", required: true)!, folder, findings);
                break;
            case "Read" or "NotebookRead" or "LS":
                paths.Add(new ShellWord(Text(input, request.Tool == "NotebookRead" ? "notebook_path" : request.Tool == "LS" ? "path" : "file_path", required: true)!), PathAccess.Read, folder, literal: true);
                break;
            case "Write" or "Edit" or "MultiEdit":
                paths.Add(new ShellWord(Text(input, "file_path", required: true)!), PathAccess.Write, folder, literal: true);
                break;
            case "NotebookEdit":
                paths.Add(new ShellWord(Text(input, "notebook_path", required: true)!), PathAccess.Write, folder, literal: true);
                break;
            case "Glob":
                paths.Add(new ShellWord(GlobFolder(Text(input, "path", required: false), Text(input, "pattern", required: false), folder)), PathAccess.Search, folder, literal: true);
                break;
            case "Grep":
                paths.Add(new ShellWord(Text(input, "path", required: false) ?? "."), PathAccess.Search, folder, literal: true);
                break;
            case "WebFetch":
                AddAddress(Text(input, "url", required: true)!, paths, hosts, findings, folder);
                break;
            default:
                ScanFields(input, paths, hosts, findings, folder);
                break;
        }

        FileTargets.Collect(findings, paths);
        foreach (var call in findings.Calls) AddCallHosts(call, hosts, findings);
        return new ToolActions(findings.Calls, paths.Paths, hosts, McpTarget(request), findings.Unclear, findings.Texts, findings.Indirect,
            findings.Git, findings.Gh, findings.Docker, findings.ClaudeWeakened, findings.Calls.Any(c => c.Stale), new LinkCache(), powerShell)
        { Code = findings.Code };
    }

    private static McpToolName? McpTarget(ToolRequest request)
    {
        if (request.Tool is "ReadMcpResourceTool" or "ListMcpResourcesTool")
            return Text(request.Input, "server", required: false) is { } server ? McpToolName.ForServer(server) : null;

        return McpToolName.TryParse(request.Tool, out var mcp) ? mcp : null;
    }

    private static void AddCallHosts(ShellCall call, List<string> hosts, ShellFindings findings)
    {
        foreach (var word in MessageWords.Without(call).Prepend(new ShellWord(call.Program)).Concat(call.Outputs).Concat(call.Inputs))
            AddHosts(word.Text, bare: true, hosts, findings);
    }

    private static void AddHosts(string text, bool bare, List<string> hosts, ShellFindings findings)
    {
        foreach (var host in HostName.Candidates(text, bare))
        {
            if (host is null) findings.Unclear.Add("Die Adresse ist nicht lesbar, schreibe sie als https://host/pfad");
            else hosts.Add(host);
        }
    }

    private static string GlobFolder(string? path, string? pattern, string? folder)
    {
        var baseFolder = path ?? folder ?? ".";
        if (string.IsNullOrEmpty(pattern)) return baseFolder;
        var joined = Path.IsPathRooted(pattern) ? pattern : Path.Combine(baseFolder, pattern);
        var wildcard = joined.IndexOfAny(['*', '?', '[', '{']);
        var prefix = wildcard < 0 ? joined : joined[..wildcard];
        var cut = prefix.LastIndexOfAny(['/', '\\']);
        return wildcard < 0 ? joined : cut < 0 ? baseFolder : prefix[..(cut + 1)];
    }

    private static void AddAddress(string text, PathCollector paths, List<string> hosts, ShellFindings findings, string? folder)
    {
        if (FileUrlPath(text) is { } path) paths.Add(new ShellWord(path), PathAccess.Unknown, folder);
        else
        {
            findings.Texts.Add(text);
            AddHosts(text, bare: true, hosts, findings);
        }
    }

    private static string? FileUrlPath(string text)
    {
        if (!text.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return null;
        var rest = text[5..];
        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            var slash = rest.IndexOf('/', 2);
            var host = slash < 0 ? rest[2..] : rest[2..slash];
            rest = (host.Length == 2 && host[1] == ':' ? host : string.Empty) + (slash < 0 ? string.Empty : rest[slash..]);
        }

        if (rest.Length >= 3 && rest[0] == '/' && char.IsAsciiLetter(rest[1]) && rest[2] == ':') rest = rest[1..];
        return Uri.UnescapeDataString(rest);
    }

    private static readonly string[] ProgramKeys = ["command", "cmd", "program", "executable"];
    private static readonly string[] ArgumentKeys = ["args", "arguments", "argv"];
    private static readonly string[] LanguageKeys = ["language", "lang", "runtime", "interpreter"];
    private static readonly string[] ShellLanguages = ["shell", "sh", "bash", "zsh"];

    private static JsonProperty? Find(JsonElement element, string[] names, JsonValueKind kind) =>
        element.EnumerateObject().Cast<JsonProperty?>().FirstOrDefault(p => names.Contains(p!.Value.Name, StringComparer.OrdinalIgnoreCase) && p.Value.Value.ValueKind == kind);

    private static (JsonProperty Program, JsonProperty Arguments)? ProgramCall(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || Find(value, ProgramKeys, JsonValueKind.String) is not { } program || string.IsNullOrEmpty(program.Value.GetString())) return null;
        var arguments = Find(value, ArgumentKeys, JsonValueKind.Array) ?? Find(value, ArgumentKeys, JsonValueKind.String);
        return arguments is { } found ? (program, found) : null;
    }

    private static bool IsShellLanguage(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object && Find(element, LanguageKeys, JsonValueKind.String) is { } language && ShellLanguages.Contains(language.Value.GetString() ?? string.Empty, StringComparer.OrdinalIgnoreCase);

    private static void RunWords(IEnumerable<string> words, string? folder, ShellFindings findings)
    {
        var list = words.ToList();
        if (list.Count == 0) return;
        if (list.Sum(word => word.Length) > ShellLimits.MaxText)
        {
            findings.Unclear.Add("Der Befehl ist zu lang, teile ihn auf");
            return;
        }

        findings.Texts.AddRange(list);
        new ShellExpander(findings).Expand(new ShellCall(list[0], list.Skip(1).Select(w => new ShellWord(w)).ToList()) { Folder = folder }, 0);
    }

    private static void RunProgram(string program, JsonElement args, string? folder, ShellFindings findings)
    {
        var text = args.ValueKind == JsonValueKind.String ? args.GetString()! : null;
        var items = args.ValueKind == JsonValueKind.Array ? args.EnumerateArray().Select(a => a.ValueKind == JsonValueKind.String ? a.GetString()! : a.ToString()).ToList() : [];
        var blank = program.Any(char.IsWhiteSpace);
        if (text is null) RunWords([program, .. items], folder, findings);
        if (text is not null || blank) ShellAnalyzer.Run($"{program} {text ?? string.Join(' ', items)}", folder, remote: false, depth: 0, findings);
        if (text is not null && blank) ShellAnalyzer.Run($"'{program.Replace("'", "'\\''")}' {text}", folder, remote: false, depth: 0, findings);
    }

    private static readonly string[] FolderKeys = ["cwd", "workdir", "working_directory", "workingDirectory", "working_dir", "workingDir", "directory", "current_directory", "currentDirectory"];

    // The folder an object names is the one of its calls
    private static string? CallFolder(JsonElement element, string? folder) =>
        Find(element, FolderKeys, JsonValueKind.String)?.Value.GetString() is { Length: > 0 } named ? ShellPath.Resolve(named, folder).Path ?? folder : folder;

    private static void PushProperties(JsonElement element, Stack<(string Key, JsonElement Value, string? Folder)> stack, string? folder, ShellFindings findings)
    {
        folder = CallFolder(element, folder);
        var paired = ProgramCall(element);
        if (paired is { } pair) RunProgram(pair.Program.Value.GetString()!, pair.Arguments.Value, folder, findings);

        var shellCode = IsShellLanguage(element);
        foreach (var property in element.EnumerateObject())
        {
            if (paired is { } used && (property.NameEquals(used.Program.Name) || property.NameEquals(used.Arguments.Name))) continue;
            stack.Push((shellCode && property.Name.Equals("code", StringComparison.OrdinalIgnoreCase) ? "command" : property.Name, property.Value, folder));
        }
    }

    private static bool ListCall(JsonElement array, string? folder, ShellFindings findings, bool joined)
    {
        var items = array.EnumerateArray().ToList();
        if (items.Count == 0 || items.Any(i => i.ValueKind != JsonValueKind.String)) return false;
        var texts = items.Select(i => i.GetString() ?? string.Empty).ToList();
        if (joined && texts.Any(t => t.Any(char.IsWhiteSpace))) ShellAnalyzer.Run(string.Join('\n', texts), folder, remote: false, depth: 0, findings);
        else if (texts[0].Any(char.IsWhiteSpace))
        {
            foreach (var text in texts) ShellAnalyzer.Run(text, folder, remote: false, depth: 0, findings);
        }
        else RunWords(texts, folder, findings);

        return true;
    }

    private static void ScanFields(JsonElement input, PathCollector paths, List<string> hosts, ShellFindings findings, string? folder)
    {
        var stack = new Stack<(string Key, JsonElement Value, string? Folder)>();
        PushProperties(input, stack, folder, findings);
        var nodes = 0;
        var budget = ShellLimits.MaxText;
        while (stack.Count > 0)
        {
            var (key, value, at) = stack.Pop();
            if (++nodes > MaxJsonNodes)
            {
                findings.Unclear.Add("Die Eingabe ist zu groß");
                return;
            }

            switch (value.ValueKind)
            {
                case JsonValueKind.Object:
                    PushProperties(value, stack, at, findings);
                    break;
                case JsonValueKind.Array:
                    if (ShellKeys.Contains(key.ToLowerInvariant()) && ListCall(value, at, findings, key.ToLowerInvariant() is "commands" or "script")) break;
                    foreach (var item in value.EnumerateArray()) stack.Push((key, item, at));
                    break;
                case JsonValueKind.String:
                    var lower = key.ToLowerInvariant();
                    var isShell = ShellKeys.Contains(lower);
                    var isAddress = AddressKeys.Any(lower.Contains);
                    var isPath = PathKeys.Any(lower.Contains);
                    var isCode = lower == "code";
                    if (!isShell && !isAddress && !isPath && !isCode) break;
                    var text = value.GetString() ?? string.Empty;
                    if (text.Length > budget)
                    {
                        findings.Unclear.Add("Die Felder sind zusammen zu lang, kürze sie");
                        text = text[..budget];
                    }

                    budget -= text.Length;
                    if (isShell) ShellAnalyzer.Run(text, at, remote: false, depth: 0, findings);
                    if (isCode)
                    {
                        findings.Texts.Add(text);
                        findings.Code.Add(text);
                        findings.Indirect = true;
                    }

                    if (isAddress) AddAddress(text, paths, hosts, findings, folder);
                    if (isPath && FileUrlPath(text) is { } path) paths.Add(new ShellWord(path), PathAccess.Unknown, folder);
                    else if (isPath && !text.Contains("://", StringComparison.Ordinal)) paths.Add(new ShellWord(text), PathAccess.Unknown, folder);
                    break;
            }
        }
    }

    private static string? Text(JsonElement input, string name, bool required)
    {
        if (!input.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return required ? throw new InvalidToolInputException($"property '{name}' is missing") : null;
        if (value.ValueKind != JsonValueKind.String) throw new InvalidToolInputException($"property '{name}' is not text");
        var text = value.GetString();
        return required && string.IsNullOrWhiteSpace(text) ? throw new InvalidToolInputException($"property '{name}' is empty") : text;
    }
}
