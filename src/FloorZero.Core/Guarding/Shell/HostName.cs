using System.Globalization;

namespace FloorZero.Core.Guarding;

internal static class HostName
{
    private const int MaxColons = 200;
    private static readonly IdnMapping Idn = new();
    private static readonly string[] Schemes = ["https", "http", "ftps", "ftp", "wss", "ws", "ssh", "git", "sftp", "scp", "svn", "smb", "file"];

    public static bool TooManyColons(string text) => text.AsSpan().Count(':') > MaxColons;

    public static IEnumerable<string?> Candidates(string text, bool bare)
    {
        if (TooManyColons(text))
        {
            yield return null;
            yield break;
        }

        HashSet<string> seen = [];
        foreach (var raw in SchemeAuthorities(text).Concat(ScpHosts(text)))
        {
            if (seen.Add(raw) && Normalize(raw) is not "" and var named) yield return named;
        }

        if (!bare) yield break;
        var cut = text.IndexOfAny(['/', '\\', '?', '#']);
        var head = cut < 0 ? text : text[..cut];
        if (head.StartsWith("--", StringComparison.Ordinal) && head.Contains('=')) head = head[(head.IndexOf('=') + 1)..];
        if (head.Length > 0 && head[0] != '-' && head[0] != '$' && Normalize(head) is { Length: > 0 } host) yield return host;
    }

    public static string? Normalize(string authority)
    {
        var text = authority.Trim();
        var at = text.LastIndexOf('@');
        if (at >= 0) text = text[(at + 1)..];
        if (text.StartsWith('['))
        {
            var close = text.IndexOf(']');
            text = close > 0 ? text[1..close] : string.Empty;
        }
        else
        {
            var colon = text.LastIndexOf(':');
            if (colon >= 0) text = text[(colon + 1)..].All(char.IsAsciiDigit) || text[(colon + 1)..].StartsWith('$') ? text[..colon] : string.Empty;
        }

        text = Uri.UnescapeDataString(text).TrimEnd('.', '\u3002', '\uFF0E', '\uFF61');
        if (text.Length > 253) return null;
        if (text.IndexOfAny(['$', '{', '}', '[', ']']) >= 0) return null;
        if (text.Length == 0 || text.Any(c => c is '*' or '\\' or '<' or '>' or '(' or ')' or '|' or '^' or '+' or '"' or '\'' or '`' or '=' or ',' or ';' or '!' or '%')) return string.Empty;
        try
        {
            return Idn.GetAscii(text).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public static bool Matches(string host, string blocked)
    {
        var entry = Normalize(blocked.Trim().TrimStart('*').TrimStart('.'));
        return entry is not null && (host == entry || host.EndsWith("." + entry, StringComparison.Ordinal));
    }

    private static IEnumerable<string> SchemeAuthorities(string text)
    {
        var last = 0;
        for (var colon = text.IndexOf(':'); colon >= 0; colon = text.IndexOf(':', colon + 1))
        {
            if (!Schemes.Any(s => EndsWithScheme(text, colon, s))) continue;
            var start = colon + 1;
            while (start < text.Length && text[start] is '/' or '\\') start++;
            if (start < last) continue;
            var end = start;
            while (end < text.Length && !(char.IsWhiteSpace(text[end]) || text[end] is '/' or '\\' or '?' or '#' or '\'' or '"')) end++;
            last = end;
            if (end > start) yield return text[start..end];
        }
    }

    private static bool EndsWithScheme(string text, int colon, string scheme)
    {
        var start = colon - scheme.Length;
        if (start < 0 || string.Compare(text, start, scheme, 0, scheme.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
        return start == 0 || !(char.IsAsciiLetterOrDigit(text[start - 1]) || text[start - 1] == '_');
    }

    private static IEnumerable<string> ScpHosts(string text)
    {
        for (var colon = text.IndexOf(':'); colon >= 0; colon = text.IndexOf(':', colon + 1))
        {
            if (colon + 2 < text.Length && text[colon + 1] is '/' or '\\' && text[colon + 2] is '/' or '\\') continue;
            var start = colon;
            while (start > 0 && (char.IsAsciiLetterOrDigit(text[start - 1]) || text[start - 1] is '.' or '-')) start--;
            if (start == colon || !char.IsAsciiLetterOrDigit(text[start]) || !char.IsAsciiLetterOrDigit(text[colon - 1])) continue;
            var from = start;
            if (start > 0 && text[start - 1] == '@')
            {
                from = start - 1;
                while (from > 0 && !(char.IsWhiteSpace(text[from - 1]) || text[from - 1] is '@' or '/' or '\\' or ':' or '\'' or '"')) from--;
            }

            if (from > 0 && (char.IsLetterOrDigit(text[from - 1]) || text[from - 1] is '_' or '/' or '\\' or '.' or '@' or '-')) continue;
            yield return text[start..colon];
        }
    }
}
