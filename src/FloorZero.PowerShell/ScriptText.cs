using System.Management.Automation.Language;
using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

public static class ScriptText
{
    public static PowerShellReading Read(string text)
    {
        if (text.Length > ShellLimits.MaxText) return PowerShellReading.Unreadable("Der Befehl ist zu lang, teile ihn auf");
        if (LoadingWords.Has(text))
            return PowerShellReading.Unreadable("Der Text enthält ein Wort, bei dem PowerShell schon beim Lesen Code lädt, benutze das Bash-Werkzeug, in einer Tabelle setze den Namen in Anführungszeichen");
        if (text.Contains("`u{", StringComparison.Ordinal) || text.Contains("`e", StringComparison.Ordinal))
            return PowerShellReading.Unreadable("`u{ und `e liest jede PowerShell-Version anders, schreibe das Zeichen aus");

        var script = Parser.ParseInput(text, out _, out var errors);
        if (errors.Length > 0) return PowerShellReading.Unreadable($"PowerShell kann den Befehl nicht lesen ({errors[0].ErrorId}), prüfe Klammern und Anführungszeichen");
        if (!StatementReader.IsPlain(script)) return PowerShellReading.Unreadable("param, begin und process gehören in eine Skriptdatei");

        var notes = new ReadingNotes();
        var tokens = new StatementReader(notes).Read(script, 0);
        return Count(tokens) > ShellLimits.MaxWords
            ? PowerShellReading.Unreadable("Der Befehl hat zu viele Wörter, teile ihn auf")
            : new PowerShellReading(tokens, notes.Kinds, notes.EachTime, notes.Unclear, notes.NoKind);
    }

    private static int Count(IReadOnlyList<ShellToken> tokens) => tokens.Sum(token => 1 + (token.Substitutions?.Sum(Count) ?? 0));
}
