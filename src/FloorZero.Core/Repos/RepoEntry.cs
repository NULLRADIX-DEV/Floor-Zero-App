using System.Text.RegularExpressions;

namespace FloorZero.Core.Repos;

public sealed partial record RepoEntry(RemoteAddress? Address, string? Folder)
{
    private const string GithubHost = "github.com";

    public static RepoEntry? Parse(string text, bool block = false)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        if (Path.IsPathRooted(text) && !text.Contains("://", StringComparison.Ordinal))
        {
            return IsReadable(text) ? new RepoEntry(null, Normalize(text)) : null;
        }

        var address = ParseAddress(text, block);
        return address is null ? null : new RepoEntry(address, null);
    }

    public bool Matches(RemoteAddress address) =>
        Address is { } entry && (address.Key == entry.Key || address.Key.StartsWith(entry.Key + "/", StringComparison.Ordinal));

    public bool IsRepositoryOf(string gitCommonDir) =>
        Folder is not null && Forms(gitCommonDir).Any(gitDir =>
            FolderForms.Any(folder => gitDir.Equals(Path.Combine(folder, ".git"), FolderPath.Comparison) || gitDir.Equals(folder, FolderPath.Comparison)));

    public bool Contains(string repoFolder) =>
        Forms(repoFolder).Any(target => FolderForms.Any(folder => FolderPath.IsInside(target, folder)));

    private IEnumerable<string> FolderForms => Folder is null ? [] : Forms(Folder);

    private static IEnumerable<string> Forms(string path) => new[] { Normalize(path), RealPath.Resolve(path) }.Distinct();

    private static bool IsReadable(string path)
    {
        try
        {
            _ = RealPath.Resolve(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static RemoteAddress? ParseAddress(string text, bool block)
    {
        var port = PortPattern().Match(text);
        if (port.Success)
        {
            var host = port.Groups["host"].Value;
            if (host.Contains('.', StringComparison.Ordinal))
            {
                return ParseBare(host + port.Groups["rest"].Value);
            }

            return block ? RemoteAddress.Create(host, "", minSegments: 0) : null;
        }

        return text.Contains(':', StringComparison.Ordinal) ? RemoteAddress.Parse(text, minSegments: 0) : ParseBare(text);
    }

    private static RemoteAddress? ParseBare(string text)
    {
        var slash = text.IndexOf('/');
        var host = slash < 0 ? text : text[..slash];
        var path = slash < 0 ? "" : text[(slash + 1)..];
        if (!host.Contains('.', StringComparison.Ordinal))
        {
            return path.Length > 0 && !path.Contains('/', StringComparison.Ordinal)
                ? RemoteAddress.Create(GithubHost, $"{host}/{path}", minSegments: 2)
                : null;
        }

        return RemoteAddress.Create(host, path, minSegments: 0);
    }

    [GeneratedRegex(@"^(?:[^:/@]+@(?=[^:/@.]+:))?(?<host>[^:/@]+):\d{1,5}(?<rest>/.*)?$")]
    private static partial Regex PortPattern();
}
