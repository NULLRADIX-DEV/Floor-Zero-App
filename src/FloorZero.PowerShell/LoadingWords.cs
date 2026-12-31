using System.Text.RegularExpressions;

namespace FloorZero.PowerShell;

internal static partial class LoadingWords
{
    public static bool Has(string text) => Words().IsMatch(text.Replace("`", string.Empty));

    // using and configuration only count where a statement can start and reads on as one
    [GeneratedRegex(@"(?<![\w\-.,'""/\\$][ \t]*)(using(?=\s+(module|assembly|namespace|type|command)(?!\w)|\s*(<#|#))|configuration(?![\w:.\\/=-]))|import-dscresource|#\s*requires",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Words();
}
