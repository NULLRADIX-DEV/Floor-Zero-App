using System.Text.RegularExpressions;
using FloorZero.Core.Repos;

namespace FloorZero.Core.Guarding;

// Blocked paths on a host, in any spelling of the address
internal static partial class AddressPaths
{
    public static bool Named(ToolActions actions, IReadOnlyList<RemoteAddress> blocked) =>
        blocked.Count > 0 && (InTexts(actions.Texts, blocked) || InGithubCalls(actions, blocked));

    private static bool InTexts(IReadOnlyList<string> texts, IReadOnlyList<RemoteAddress> blocked) =>
        texts.SelectMany(Spellings).Any(text => blocked.Any(address => Holds(text, address.Key)));

    private static IEnumerable<string> Spellings(string text)
    {
        var lower = Uri.UnescapeDataString(text).ToLowerInvariant().Replace('\\', '/');
        yield return Unify(lower);
        var withoutPort = Port().Replace(lower, string.Empty);
        if (withoutPort != lower) yield return Unify(withoutPort);
    }

    private static string Unify(string text) =>
        GithubAddress.Aliases.Aggregate(Separators().Replace(text.Replace(':', '/'), "/"), (result, alias) => result.Replace(alias, $"{GithubAddress.Host}/"));

    private static bool Holds(string text, string key)
    {
        for (var at = text.IndexOf(key, StringComparison.Ordinal); at >= 0; at = text.IndexOf(key, at + 1, StringComparison.Ordinal))
        {
            if ((at == 0 || !IsNamePart(text[at - 1])) && Ends(text, at + key.Length)) return true;
        }

        return false;
    }

    internal static bool Ends(string text, int at)
    {
        if (text.AsSpan(at).StartsWith(".git", StringComparison.Ordinal)) at += 4;
        if (at >= text.Length) return true;
        // A dot goes on with the name only when more of it follows
        return !IsNamePart(text[at]) && (text[at] != '.' || at + 1 == text.Length || !IsNamePart(text[at + 1]));
    }

    private static bool IsNamePart(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';

    private static bool InGithubCalls(ToolActions actions, IReadOnlyList<RemoteAddress> blocked)
    {
        var slugs = blocked.Where(address => address.Host == GithubAddress.Host).Select(address => address.Path).ToList();
        return slugs.Count > 0 && (GithubCalls.Name(actions.Calls, slugs) || GithubCalls.SearchAddress(actions.Texts, slugs));
    }

    [GeneratedRegex(@":\d{1,5}(?=/|$|\s|['""])", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Port();

    [GeneratedRegex(@"(?:\.?/)+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Separators();
}
