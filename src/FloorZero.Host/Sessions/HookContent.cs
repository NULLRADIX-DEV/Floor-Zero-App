using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FloorZero.Core;

namespace FloorZero.Host.Sessions;

// Says what is wrong with one file of a .claude folder
public static partial class HookContent
{
    private const string Event = "PermissionRequest";
    private const string HeadMark = "---";
    private const string Advice = "Bitte den Eintrag aus der Datei nehmen oder das Repo ohne Floor Zero bearbeiten.";

    private const string Hooked = $"enthält einen Hook auf {Event}, er könnte anstelle des Wächters zustimmen.";
    private const string Foreign = "enthält einen Hook, damit würde das Repo selbst in die Sitzung eingreifen.";
    private const string Plugin = "gehört zu einem Plugin, es kann eigene Hooks mitbringen.";

    private static readonly string[] DefinitionAreas = ["agents", "commands", "skills"];

    // The CLI runs what these name
    private static readonly string[] ProgramSettings =
    [
        "apiKeyHelper", "awsAuthRefresh", "awsCredentialExport", "customHeadersHelper", "fileSuggestion", "gcpAuthRefresh",
        "otelHeadersHelper", "policyHelper", "processWrapper", "sshHostCommands", "statusLine", "subagentStatusLine",
    ];

    // Null when the file is harmless
    public static string? Check(ClaudeFile found) => Reason(found) is { } reason ? $"{reason} {Advice}" : null;

    private static string? Reason(ClaudeFile found)
    {
        var (file, area) = found;
        if (area == "" && ClaudeFiles.IsSettings(file.Name))
        {
            return Settings(File.ReadAllText(file.FullName));
        }

        if (Same(file.Name, "plugin.json") && Same(file.Directory!.Name, ".claude-plugin"))
        {
            return Plugin;
        }

        return DefinitionAreas.Contains(area) && Same(file.Extension, ".md") ? Head(file.FullName) : null;
    }

    private static string? Settings(string text)
    {
        using var document = JsonDocument.Parse(text);
        var entries = document.RootElement.EnumerateObject().ToList();
        if (entries.Exists(entry => entry.NameEquals("disableSkillShellExecution") && entry.Value.ValueKind != JsonValueKind.True))
        {
            return "setzt disableSkillShellExecution nicht auf true, Skills dürfen hier keine Befehle selbst ausführen.";
        }

        var program = entries.Find(entry => ProgramSettings.Contains(entry.Name) && entry.Value.ValueKind != JsonValueKind.Null);
        if (program.Value.ValueKind != JsonValueKind.Undefined)
        {
            return $"setzt {program.Name}, damit würde ein eigenes Programm des Repos starten.";
        }

        var hooks = Members(document, "hooks");
        if (hooks.Exists(hook => hook.NameEquals(Event)))
        {
            return Hooked;
        }

        if (hooks.Count > 0)
        {
            return Foreign;
        }

        if (Members(document, "enabledPlugins").Exists(plugin => plugin.Value.ValueKind != JsonValueKind.False))
        {
            return "schaltet ein Plugin ein, es kann eigene Hooks mitbringen.";
        }

        var variable = Members(document, "env").Select(entry => entry.Name).FirstOrDefault(IsForbidden);
        return variable is null ? null : $"setzt {variable}, das ist in den Einstellungen eines Repos nicht erlaubt.";
    }

    // Every entry counts, a name may stand twice
    private static List<JsonProperty> Members(JsonDocument document, string name) =>
        document.RootElement.EnumerateObject()
            .Where(property => property.NameEquals(name))
            .SelectMany(property => property.Value.EnumerateObject().ToList())
            .ToList();

    private static bool IsForbidden(string name) =>
        !PlainName().IsMatch(name)
        || ControlVariables.SteersSession(name)
        || ControlVariables.SteersRepo(name)
        || ControlVariables.SteersPrograms(name, StringComparison.OrdinalIgnoreCase);

    // Only keys count, a description may talk about all of this
    private static string? Head(string file)
    {
        var keys = Key().Matches(Unescaped(string.Join('\n', HeadLines(file)))).Select(match => match.Groups["name"].Value).ToHashSet();
        if (!keys.Contains("hooks"))
        {
            return null;
        }

        return keys.Contains(Event) ? Hooked : Foreign;
    }

    private static IEnumerable<string> HeadLines(string file)
    {
        using var lines = File.ReadLines(file).SkipWhile(string.IsNullOrWhiteSpace).GetEnumerator();
        if (!lines.MoveNext() || lines.Current.TrimEnd() != HeadMark)
        {
            yield break;
        }

        while (lines.MoveNext() && lines.Current.TrimEnd() != HeadMark)
        {
            yield return lines.Current;
        }
    }

    // Character codes and line continuations of a quoted YAML text
    private static string Unescaped(string head) => Escape().Replace(
        head,
        match => match.Groups["code"] is { Success: true } code
            ? ((char)int.Parse(code.ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString()
            : "");

    // A key of a YAML block or flow mapping, also behind a list dash, anchor or tag
    [GeneratedRegex(@"(?:^[ \t]*(?:[-?][ \t]+)*|[{\[,]\s*)(?:[&!]\S*[ \t]+)*([""']?)(?<name>\w+)\1[ \t]*(?::|$)", RegexOptions.Multiline)]
    private static partial Regex Key();

    [GeneratedRegex(@"\\(?:x(?<code>[0-9A-Fa-f]{2})|u(?<code>[0-9A-Fa-f]{4})|U[0-9A-Fa-f]{4}(?<code>[0-9A-Fa-f]{4})|\n[ \t]*)")]
    private static partial Regex Escape();

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex PlainName();

    private static bool Same(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);
}
