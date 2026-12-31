using FloorZero.Core.Text;

namespace FloorZero.Core.Activity;

internal static class TextLine
{
    private const string Ellipsis = "…";
    private const string FormatSigns = "#-*_=>`~|+. ";

    // Null when there is no line with text
    public static string? First(string? text, int length, LineKind kind = LineKind.Plain)
    {
        if (text is null) return null;

        var lines = VisibleText.Lines(text).ToList();
        if (kind == LineKind.Prose) lines = lines.Where(line => !OnlyFormats(line)).Select(Unmarked).ToList();
        if (lines.Count == 0) return null;

        var first = kind == LineKind.Command ? Math.Max(0, lines.FindIndex(line => line[0] != '#')) : 0;
        var line = lines[first];
        if (first < lines.Count - 1 && !line.EndsWith(Ellipsis, StringComparison.Ordinal)) line += " " + Ellipsis;
        return Cut(line, length);
    }

    private static string Cut(string line, int length)
    {
        if (line.Length <= length) return line;

        var kept = length - Ellipsis.Length;
        if (char.IsHighSurrogate(line[kept - 1])) kept--;
        return string.Concat(line.AsSpan(0, kept), Ellipsis);
    }

    private static bool OnlyFormats(string line) =>
        line.StartsWith("```", StringComparison.Ordinal) || line.All(FormatSigns.Contains);

    // Headings, quotes, list marks and bold around the line
    private static string Unmarked(string line)
    {
        while (line.IndexOf(' ') is var space and > 0 && line.AsSpan(0, space).IndexOfAnyExcept("#>*-") < 0)
        {
            line = line[(space + 1)..].TrimStart();
        }

        return line.Length > 4 && line.StartsWith("**", StringComparison.Ordinal) && line.EndsWith("**", StringComparison.Ordinal)
            ? line[2..^2]
            : line;
    }
}
