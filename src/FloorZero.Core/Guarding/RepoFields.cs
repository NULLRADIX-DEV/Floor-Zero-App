using System.Text.Json;
using FloorZero.Core.Repos;

namespace FloorZero.Core.Guarding;

// Blocked paths whose owner and repo arrive as fields of another server's tool
internal static class RepoFields
{
    private static readonly HashSet<string> OwnerKeys = new(["owner", "org", "organization", "user", "username", "namespace", "workspace_slug"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> RepoKeys = new(["repo", "repository", "repo_name", "repository_name", "project", "full_name", "slug"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> SearchKeys = new(["q", "query"], StringComparer.OrdinalIgnoreCase);

    public static bool Named(JsonElement input, IReadOnlyList<RemoteAddress> blocked)
    {
        if (blocked.Count == 0) return false;
        var pending = new Stack<JsonElement>([input]);
        while (pending.TryPop(out var element))
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray()) pending.Push(item);
            }
            else if (element.ValueKind == JsonValueKind.Object)
            {
                if (NamedIn(element, blocked)) return true;
                foreach (var property in element.EnumerateObject()) pending.Push(property.Value);
            }
        }

        return false;
    }

    private static bool NamedIn(JsonElement element, IReadOnlyList<RemoteAddress> blocked)
    {
        List<string> owners = [], repos = [], searched = [];
        foreach (var property in element.EnumerateObject())
        {
            if (OwnerKeys.Contains(property.Name) && OwnerName(property.Value) is { } owner) owners.Add(GithubAddress.PathOf(owner));
            else if (SearchKeys.Contains(property.Name)) searched.AddRange(Texts(property.Value).SelectMany(GithubCalls.SearchWords));
            else if (RepoKeys.Contains(property.Name) && property.Value.ValueKind == JsonValueKind.String) repos.Add(GithubAddress.PathOf(property.Value.GetString()!));
        }

        var names = repos.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return blocked.Any(address =>
            searched.Any(named => GithubAddress.Covers(address.Path, named))
            || repos.Any(repo => repo.Contains('/') && GithubAddress.Covers(address.Path, repo))
            || owners.Any(owner => GithubAddress.Covers(address.Path, owner)
                                   || address.Path.StartsWith(owner + "/", StringComparison.OrdinalIgnoreCase) && names.Contains(address.Path[(owner.Length + 1)..])));
    }

    private static IEnumerable<string> Texts(JsonElement value) =>
        (value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToArray() : [value])
        .Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!);

    private static string? OwnerName(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object && !value.TryGetProperty("login", out value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
