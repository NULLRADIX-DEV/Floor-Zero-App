using System.Text.RegularExpressions;
using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

// How PowerShell reads a path, written so that the path rules read the same
internal static partial class CmdletPath
{
    public static ShellToken Of(ShellToken word, WordReader words)
    {
        if (Provider().IsMatch(word.Text)) words.Refuse("Der Pfad gehört nicht zum Dateisystem");
        if (word.Text.StartsWith('-')) return word with { Text = ".\\" + word.Text };
        return word.Text.StartsWith('/') && OperatingSystem.IsWindows() ? word with { Text = word.Text.Replace('/', '\\') } : word;
    }

    // For cmdlets outside the table a colon may also stand in a text or an address
    public static bool IsProviderArgument(string word)
    {
        var value = word.StartsWith('-') ? word[(word.IndexOf(':') + 1)..] : word;
        if (!Provider().IsMatch(value)) return false;
        var colon = value.IndexOf(':');
        var rest = value[(colon + 1)..];
        var address = rest.StartsWith("//", StringComparison.Ordinal) && WebSchemes.Contains(value[..colon], StringComparer.OrdinalIgnoreCase);
        return !rest.StartsWith(' ') && !address;
    }

    private static readonly string[] WebSchemes = ["http", "https", "ftp"];

    [GeneratedRegex(@"^[^\\/$]{2,}:|::", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Provider();
}
