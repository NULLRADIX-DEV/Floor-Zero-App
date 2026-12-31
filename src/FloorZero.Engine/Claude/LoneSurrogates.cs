using System.Text.RegularExpressions;

namespace FloorZero.Engine.Claude;

internal static partial class LoneSurrogates
{
    private const string Replacement = "\uFFFD";

    public static string Replace(string line)
    {
        var repaired = RawSurrogate().Replace(line, Replacement);
        return repaired.Contains("\\ud", StringComparison.OrdinalIgnoreCase)
            ? EscapedSurrogate().Replace(repaired, ReplaceEscaped)
            : repaired;
    }

    private static string ReplaceEscaped(Match match) =>
        match.Groups["high"].Success ? (match.Groups["low"].Success ? match.Value : "\\ufffd")
        : match.Groups["loneLow"].Success ? "\\ufffd"
        : match.Value;

    [GeneratedRegex(@"[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
    private static partial Regex RawSurrogate();

    // Whole escapes are consumed one by one, so an escaped backslash never starts a match
    [GeneratedRegex(@"\\(?:u(?<high>[dD][89abAB][0-9a-fA-F]{2})(?<low>\\u[dD][c-fC-F][0-9a-fA-F]{2})?|u(?<loneLow>[dD][c-fC-F][0-9a-fA-F]{2})|.)", RegexOptions.Singleline)]
    private static partial Regex EscapedSurrogate();
}
