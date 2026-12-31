namespace FloorZero.Host.Commands;

internal static class LoginCommand
{
    // PowerShell ends a single quoted string at each of these
    private static readonly string[] PowerShellQuotes = ["'", "\u2018", "\u2019", "\u201A", "\u201B"];

    public static string Where => OperatingSystem.IsWindows() ? "In PowerShell ausführen" : "In der Shell ausführen";

    // The CEO signs in himself, Floor Zero never starts this
    public static string For(string configDirectory) => OperatingSystem.IsWindows()
        ? $"$env:CLAUDE_CONFIG_DIR = '{PowerShellQuotes.Aggregate(configDirectory, (text, quote) => text.Replace(quote, quote + quote))}'; claude auth login"
        : $"CLAUDE_CONFIG_DIR='{configDirectory.Replace("'", "'\\''")}' claude auth login";
}
