using System.Text.RegularExpressions;

namespace FloorZero.Core.Repos;

public sealed partial record RemoteAddress(string Host, string Path)
{
    public string Key => Path.Length == 0 ? Host : $"{Host}/{Path}";

    public string Owner => Path[..Path.IndexOf('/')];

    public bool IsOwnerAndRepoOnly => Path.Count(character => character == '/') == 1;

    public static RemoteAddress? Parse(string url, int minSegments = 2)
    {
        if (url.Any(character => char.IsWhiteSpace(character) || char.IsControl(character) || character is '\\' or '%' or '?' or '#'))
        {
            return null;
        }

        var match = UrlPattern().Match(url);
        if (match.Success)
        {
            var passwordAllowed = match.Groups["scheme"].Value.Equals("https", StringComparison.OrdinalIgnoreCase);
            return !match.Groups["password"].Success || passwordAllowed
                ? Create(match.Groups["host"].Value, match.Groups["path"].Value, minSegments)
                : null;
        }

        match = ScpPattern().Match(url);
        return match.Success ? Create(match.Groups["host"].Value, match.Groups["path"].Value, minSegments) : null;
    }

    public static RemoteAddress? Create(string host, string path, int minSegments)
    {
        host = host.ToLowerInvariant();
        if (host.Length < 2 || !HostPattern().IsMatch(host))
        {
            return null;
        }

        path = path.StartsWith('/') ? path[1..] : path;
        path = path.TrimEnd('/');
        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^4];
        }

        var segments = path.Length == 0 ? [] : path.ToLowerInvariant().Split('/');
        if (segments.Length < minSegments || segments.Any(segment => !SegmentPattern().IsMatch(segment) || segment is "." or ".."))
        {
            return null;
        }

        return new RemoteAddress(host, string.Join('/', segments));
    }

    [GeneratedRegex(@"^(?<scheme>https|ssh)://(?:[A-Za-z0-9._][A-Za-z0-9._-]*(?::(?<password>[A-Za-z0-9._~-]+))?@)?(?<host>[A-Za-z0-9][A-Za-z0-9.-]*)(?::\d{1,5})?(?<path>/.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"^(?:[A-Za-z0-9._][A-Za-z0-9._-]*@)?(?<host>[A-Za-z0-9][A-Za-z0-9.-]*):(?<path>.+)$")]
    private static partial Regex ScpPattern();

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)*$")]
    private static partial Regex HostPattern();

    [GeneratedRegex(@"^[a-z0-9._~-]+$")]
    private static partial Regex SegmentPattern();
}
