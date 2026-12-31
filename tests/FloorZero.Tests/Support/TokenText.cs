using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Support;

public static class TokenText
{
    public static string Of(PowerShellReading reading) => Line(reading.Tokens);

    private static string Line(IReadOnlyList<ShellToken> tokens)
    {
        var text = string.Join(' ', tokens.Select(Text));
        return text.EndsWith(" ;", StringComparison.Ordinal) ? text[..^2] : text;
    }

    private static string Text(ShellToken token)
    {
        if (token.Substitutions is { } inner) return string.Concat(inner.Select(sub => $"$({Line(sub)})"));
        return token.Kind == TokenKind.Word && (token.Text.Length == 0 || token.Text.Contains(' ')) ? $"'{token.Text}'" : token.Text;
    }
}
