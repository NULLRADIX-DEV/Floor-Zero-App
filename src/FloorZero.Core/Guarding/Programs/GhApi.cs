using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

public sealed partial record GhApi(string Method, IReadOnlyList<string> Segments, bool IsGraphql, string Query, IReadOnlyDictionary<string, string> Fields, bool UnreadableBody, string? Hint = null)
{
    private static readonly OptionSet Options = OptionSet.Strict(
        "-X --method -H --header -f --raw-field -F --field -q --jq -t --template --input --hostname --cache -p --preview",
        "-i --include --paginate --slurp --silent --verbose");

    private static readonly HashSet<string> ReadMethods = ["GET", "HEAD"];
    private static readonly HashSet<string> HarmlessMutations = new(["addComment", "addReaction", "createIssue", "createPullRequest", "addPullRequestReview", "resolveReviewThread", "minimizeComment"], StringComparer.OrdinalIgnoreCase);

    public bool IsWrite => IsGraphql
        ? UnreadableBody || Query.Length == 0 || MutationWord().IsMatch(Query)
        : !ReadMethods.Contains(Method);

    internal static GhApi Parse(List<ShellWord> rest)
    {
        const string hint = "gh api braucht einen ausgeschriebenen Pfad, zum Beispiel gh api repos/o/r/pulls";
        var args = OptionReader.Read(rest, Options);
        if (args.Unknown.Count > 0) throw new UnclearException($"Die Option {args.Unknown[0]} von gh api ist nicht lesbar. {hint}");
        if (args.Positionals.Count != 1 || args.Positionals[0].Dynamic) throw new UnclearException(hint);
        args.RejectRepeated("gh api", "-f", "--raw-field", "-F", "--field", "-H", "--header");
        if (args.ValuesOf("-X", "--method").Count() > 1) throw new UnclearException("gh api -X steht mehrfach, schreibe es nur einmal");
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var unreadable = args.Has("--input");
        foreach (var field in args.ValuesOf("-f", "--raw-field", "-F", "--field"))
        {
            var equals = field.Text.IndexOf('=');
            if (equals < 0) continue;
            var value = field.Text[(equals + 1)..];
            fields[field.Text[..equals]] = value;
            unreadable |= value.StartsWith('@');
        }

        var hasBody = args.Has("--input", "-f", "--raw-field", "-F", "--field");
        var method = args.ValueOf("-X", "--method")?.Text.ToUpperInvariant() ?? (hasBody ? "POST" : "GET");
        var endpoint = Scheme().Replace(args.Positionals[0].Text, string.Empty).Split('?')[0].Trim('/');
        var segments = endpoint.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var graphql = endpoint == "graphql";
        var query = graphql && fields.TryGetValue("query", out var q) && !q.StartsWith('@') ? q : string.Empty;
        var api = new GhApi(method, segments, graphql, query, fields, unreadable);
        return api with { Hint = api.UnreadableWrite(segments) };
    }

    private string? UnreadableWrite(string[] segments)
    {
        if (!IsWrite) return null;
        if (IsGraphql)
        {
            var names = Mutations(Query);
            return UnreadableBody || Query.Length == 0 || names.Count == 0 && MutationWord().IsMatch(Query) || names.Any(n => !HarmlessMutations.Contains(n))
                ? "gh api graphql mit Änderungen ist nicht lesbar, benutze einen gh-Befehl wie gh pr merge, gh pr create oder gh repo edit"
                : null;
        }

        return UnreadableBody && segments is ["repos", _, _]
            ? "gh api ändert das Repo mit einer Datei als Inhalt, benutze gh repo edit oder schreibe die Felder mit -f name=wert"
            : null;
    }

    private static List<string> Mutations(string query) =>
        [.. MutationName().Matches(MutationHead().Replace(query, "mutation")).Select(m => m.Groups[1].Value).Where(n => n != "mutation")];

    [GeneratedRegex(@"^[a-z]+://[^/]*/?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Scheme();

    [GeneratedRegex(@"\bmutation\s+\w+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex MutationHead();

    [GeneratedRegex(@"(\w+)\s*\(", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex MutationName();

    [GeneratedRegex(@"\bmutation\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex MutationWord();
}
