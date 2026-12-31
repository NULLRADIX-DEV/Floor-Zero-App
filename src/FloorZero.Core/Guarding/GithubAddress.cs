namespace FloorZero.Core.Guarding;

// The spellings of addresses that lead to owners and repos
internal static class GithubAddress
{
    public const string Host = "github.com";

    public static readonly string[] ApiPrefixes = ["repos", "orgs", "users"];

    // Other addresses that lead to the same owners and repos
    public static readonly string[] Aliases =
        [.. ApiPrefixes.Select(prefix => $"api.{Host}/{prefix}/"), "raw.githubusercontent.com/", $"codeload.{Host}/"];

    public static bool Covers(string blocked, string named) =>
        named.Equals(blocked, StringComparison.OrdinalIgnoreCase) || named.StartsWith(blocked + "/", StringComparison.OrdinalIgnoreCase);

    // The path of a name or an address, the host is not compared
    public static string PathOf(string value)
    {
        var text = Uri.UnescapeDataString(value.Trim()).Replace('\\', '/').Split('?', '#')[0];
        var scheme = text.IndexOf("://", StringComparison.Ordinal);
        var address = scheme >= 0 || ShellPath.ScpLike(text);
        if (scheme >= 0) text = text[(scheme + 3)..];
        var parts = text.Split(address && scheme < 0 ? [':', '/'] : ['/'], StringSplitOptions.RemoveEmptyEntries)
            .Where(part => part != ".")
            .Select(part => part.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? part[..^4] : part)
            .ToList();
        // A host is the only part with a dot that stands in front of an owner
        if (parts.Count > 1 && (address || parts[0].Contains('.')))
        {
            var api = parts[0].StartsWith("api.", StringComparison.OrdinalIgnoreCase);
            parts.RemoveAt(0);
            if (api && parts.Count > 1 && ApiPrefixes.Contains(parts[0], StringComparer.OrdinalIgnoreCase)) parts.RemoveAt(0);
        }

        return string.Join('/', parts);
    }
}
