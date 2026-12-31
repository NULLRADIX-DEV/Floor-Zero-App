using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

internal static partial class ForbiddenVariables
{
    internal static readonly HashSet<string> Unreadable = ["declare", "typeset", "readonly", "local", "read", "mapfile", "readarray", "unset", "set", "shopt", "getopts"];
    private static readonly string[] PlainSets = ["-e", "-u", "-x", "-eu", "-euo pipefail", "-eo pipefail", "-o pipefail"];

    public static string? NameOf(string text)
    {
        var match = Assignment().Match(text);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool IsUnreadableBuiltin(ShellCall call) =>
        Unreadable.Contains(call.Name) && !(call.Name == "set" && !call.Arguments.Any(a => a.Dynamic || a.Glob) && PlainSets.Contains(string.Join(' ', call.Arguments.Select(a => a.Text))));

    public static string UnreadableHint(string name) => name switch
    {
        "read" or "mapfile" or "readarray" => $"{name} ist nicht lesbar, setze Variablen nur mit NAME=wert oder export NAME=wert, und gehe Zeilen mit for x in a b; do ... done oder xargs durch",
        "set" => "set ist nur als set -e, -u, -x, -eu, -euo pipefail, -eo pipefail oder -o pipefail lesbar",
        _ => $"{name} ist nicht lesbar, setze Variablen nur mit NAME=wert oder export NAME=wert",
    };

    public static void Check(string name)
    {
        if (!ControlVariables.SteersPrograms(name, StringComparison.Ordinal)) return;
        var way = name is "GIT_EDITOR" or "GIT_SEQUENCE_EDITOR" ? ", benutze git -c core.editor=true rebase --continue" : name.StartsWith("GIT_", StringComparison.Ordinal) ? ", benutze git -c name=wert" : string.Empty;
        throw new UnclearException($"Die Variable {name} darf nicht gesetzt werden{way}");
    }

    public static void CheckExport(IReadOnlyList<ShellWord> words)
    {
        if (words.Count == 0) throw new UnclearException("export braucht NAME=wert, zum Beispiel export FOO=1");
        foreach (var word in words)
        {
            if (word.Dynamic || NameOf(word.Text) is not { } name) throw new UnclearException("export erlaubt nur NAME=wert mit ausgeschriebenem Namen");
            Check(name);
        }
    }

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_]*)\+?=", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Assignment();
}
