using System.Text;

namespace FloorZero.Core.Text;

public static class Utf8Limit
{
    private const string Suffix = " [gekürzt]";

    public static string Cut(string text, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(text) <= maxBytes) return text;

        var budget = maxBytes - Encoding.UTF8.GetByteCount(Suffix);
        ArgumentOutOfRangeException.ThrowIfNegative(budget, nameof(maxBytes));

        var bytes = 0;
        var chars = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > budget) break;
            chars += rune.Utf16SequenceLength;
        }

        return string.Concat(text.AsSpan(0, chars), Suffix);
    }
}
