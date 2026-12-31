using FloorZero.Core.Guarding;
using ShellKind = FloorZero.Core.Guarding.TokenKind;

namespace FloorZero.PowerShell;

internal static class Tokens
{
    public static readonly ShellToken Next = new(ShellKind.Separator, ";");

    public static readonly ShellToken Pipe = new(ShellKind.Separator, "|");

    public static readonly ShellToken Output = new(ShellKind.Redirect, ">");

    public static ShellToken Separator(string text) => new(ShellKind.Separator, text);

    public static ShellToken Word(string text, bool dynamic = false) => new(ShellKind.Word, text, dynamic);

    // A value nobody knows, with the commands that run to make it
    public static ShellToken Computed(params IEnumerable<IReadOnlyList<ShellToken>> inner)
    {
        var filled = inner.Where(tokens => tokens.Count > 0).ToList();
        return new ShellToken(ShellKind.Word, "$(...)", true, filled.Count == 0 ? null : filled);
    }

    // The words a value is made of stay visible to the path and address rules
    public static ShellToken ComputedFrom(IEnumerable<ShellToken> words)
    {
        var parts = words.ToList();
        List<ShellToken> plain = [.. parts.Where(word => word.Substitutions is null && word.Text.Length > 0).Select(Rooted)];
        if (plain.Count > 0) plain.Insert(0, Word("echo"));
        return Computed([.. parts.SelectMany(word => word.Substitutions ?? []), plain]);
    }

    // In PowerShell a lone / is the root of the current drive
    private static ShellToken Rooted(ShellToken word) => word.Text == "/" && OperatingSystem.IsWindows() ? word with { Text = "\\" } : word;

    // For patterns: what runs in them counts, their text names no path
    public static IEnumerable<ShellToken> OnlyCommands(IEnumerable<ShellToken> words) => words.Where(word => word.Substitutions is not null);

    // Where a text is joined or cut, a separator alone names no place
    public static IEnumerable<ShellToken> WithoutSeparators(IEnumerable<ShellToken> words) =>
        words.Where(word => word.Substitutions is not null || word.Text.Trim('/', '\\').Length > 0);
}
