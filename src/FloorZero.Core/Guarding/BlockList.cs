using FloorZero.Core.Repos;

namespace FloorZero.Core.Guarding;

// Whole hosts and single paths on a host
internal sealed record BlockList(IReadOnlyList<string> Hosts, IReadOnlyList<RemoteAddress> Paths, string? Unreadable)
{
    public static BlockList Read(IEnumerable<string> entries)
    {
        List<string> hosts = [];
        List<RemoteAddress> paths = [];
        foreach (var entry in entries.Where(entry => !string.IsNullOrWhiteSpace(entry)))
        {
            var text = entry.Trim().TrimStart('*').TrimStart('.');
            var parsed = RepoEntry.Parse(text, block: true);
            if (parsed?.Address is { Path.Length: > 0 } path) paths.Add(path);
            else if (parsed?.Address is { } whole) hosts.Add(whole.Host);
            else if (parsed is null && BareHost(text) is { } host) hosts.Add(host);
            else return new BlockList([], [], UserInfo.Strip(entry));
        }

        return new BlockList(hosts, paths, null);
    }

    // Names RepoEntry does not take, like one without a dot or with other letters
    private static string? BareHost(string text) =>
        !text.Any(c => c == '/' || char.IsWhiteSpace(c)) && HostName.Normalize(text) is { Length: > 0 } host ? host : null;
}
