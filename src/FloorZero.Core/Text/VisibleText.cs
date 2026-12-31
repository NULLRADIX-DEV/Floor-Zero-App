using System.Globalization;
using System.Text;

namespace FloorZero.Core.Text;

// Signs that hide or turn text must not change what the CEO reads
public static class VisibleText
{
    private static readonly char[] LineEnds = ['\r', '\n', '\v', '\f', '\u0085', '\u2028', '\u2029'];

    // Blank to the eye, but neither a blank nor a format sign
    private static readonly HashSet<int> Fillers = [0x115F, 0x1160, 0x2800, 0x3164, 0xFFA0];

    // Every such sign is written out
    public static string Of(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Replace("\r\n", "\n"))
        {
            var hides = c is not ('\n' or '\t') && char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format;
            if (hides) result.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}");
            else result.Append(c);
        }

        return result.ToString();
    }

    // Lines of a foreign text without these signs
    public static IEnumerable<string> Lines(string text) =>
        text.Split(LineEnds).Select(Clean).Where(line => line.Length > 0);

    private static string Clean(string line)
    {
        var shown = new StringBuilder(line.Length);
        foreach (var rune in line.EnumerateRunes())
        {
            if (rune.Value == '\t') shown.Append(' ');
            else if (!Hides(rune)) shown.Append(rune.ToString());
        }

        return shown.ToString().Trim();
    }

    private static bool Hides(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format || Fillers.Contains(rune.Value);
}
