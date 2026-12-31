using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

// Blocked owners and repos in calls of gh, which also takes them without the host
internal static partial class GithubCalls
{
    private static readonly string[] OwnerOptions = ["--owner", "--org"];
    private static readonly string[] SearchOptions = ["--search", "-S"];

    public static bool Name(IReadOnlyList<ShellCall> calls, List<string> slugs)
    {
        var gh = calls.Where(call => call.Name == "gh").ToList();
        return gh.SelectMany(MessageWords.Without).Any(word => slugs.Any(slug => Means(word.Text, slug)))
               || gh.SelectMany(ListedOwners).Any(owner => slugs.Contains(owner, StringComparer.OrdinalIgnoreCase))
               || gh.Where(IsSearch).SelectMany(call => call.Arguments).Any(word => SearchNames(word.Text, slugs))
               || gh.SelectMany(call => ValuesOf(call, SearchOptions)).Any(value => SearchNames(value, slugs))
               || gh.Any(call => QueryNames(call, slugs));
    }

    // The query part of an address of GitHub
    public static bool SearchAddress(IReadOnlyList<string> texts, List<string> slugs) =>
        texts.Select(text => text.Split('?', 2))
            .Any(parts => parts.Length == 2 && parts[0].Contains(GithubAddress.Host, StringComparison.OrdinalIgnoreCase) && SearchNames(parts[1], slugs));

    // The owners and repos that search words like org:name carry
    public static IEnumerable<string> SearchWords(string text) =>
        SearchWord().Matches(Uri.UnescapeDataString(text)).Select(match => match.Groups[1].Value);

    private static bool SearchNames(string text, List<string> slugs) =>
        SearchWords(text).Any(named => slugs.Any(slug => GithubAddress.Covers(slug, named)));

    private static bool IsSearch(ShellCall call) => call.Gh is { } gh && (gh.Is("search") || gh.Api is { Segments: ["search", ..] });

    private static bool Means(string word, string slug)
    {
        var text = word.ToLowerInvariant();
        if (text.StartsWith("--", StringComparison.Ordinal)) text = text[(text.IndexOf('=') + 1)..];
        else if (text.StartsWith('-') && text.Length > 2) text = text[2..];
        text = text.TrimStart('=', '/').Replace(':', '/');
        var prefix = GithubAddress.ApiPrefixes.Select(p => p + "/").FirstOrDefault(p => text.StartsWith(p, StringComparison.Ordinal));
        if (prefix is not null) text = text[prefix.Length..];
        // A single word without a slash is a repo of the own account
        return text.StartsWith(slug, StringComparison.Ordinal) && AddressPaths.Ends(text, slug.Length)
                                                             && (prefix is not null || text.Contains('/'));
    }

    // Owners that gh takes as a single word
    private static IEnumerable<string> ListedOwners(ShellCall call)
    {
        if (call.Gh is not { } gh) return [];
        var named = ValuesOf(call, OwnerOptions).SelectMany(value => value.Split(','));
        return gh.Is("repo", "list", "ls") ? named.Concat(gh.Args.Positionals.Skip(1).Select(word => word.Text)) : named;
    }

    // The values of these options, written apart, with = or attached to a single letter
    private static IEnumerable<string> ValuesOf(ShellCall call, string[] options)
    {
        var words = call.Arguments.Select(word => word.Text).ToList();
        foreach (var (index, word) in words.Index())
        {
            if (options.Contains(word) && index + 1 < words.Count) yield return words[index + 1];
            else if (options.FirstOrDefault(o => word.StartsWith(o, StringComparison.Ordinal) && (o.Length == 2 ? word.Length > 2 : word.StartsWith(o + "=", StringComparison.Ordinal))) is { } option)
                yield return word[option.Length..].TrimStart('=');
        }
    }

    // A graphql query names owner and repo apart, in literals and fields
    private static bool QueryNames(ShellCall call, List<string> slugs)
    {
        if (call.Gh?.Api is not { IsGraphql: true } api) return false;
        var names = Literal().Matches(api.Query).Select(match => match.Groups[1].Value)
            .Concat(api.Fields.Where(field => field.Key != "query").Select(field => field.Value))
            .SelectMany(value => SearchWords(value).Append(value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return slugs.Any(slug => names.Contains(slug) || slug.Split('/').All(names.Contains));
    }

    [GeneratedRegex(@"(?<![\w-])(?:org|user|owner|repo):[""']?([^\s""'()|,&=+]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.None, matchTimeoutMilliseconds: 200)]
    private static partial Regex SearchWord();

    [GeneratedRegex("\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Literal();
}
