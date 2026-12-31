using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

// The git, gh and tool calls that only read
internal static partial class ReadingCalls
{
    private const string OwnServer = "floorzero";

    private static readonly HashSet<string> GitReaders =
        ["grep", "ls-remote", "diff-tree", "for-each-ref", "name-rev", "show-branch", "range-diff", "verify-commit", "help", "version"];

    private static readonly HashSet<string> GhVerbs = ["view", "list", "ls", "diff", "checks", "status", "watch"];
    private static readonly HashSet<string> GhGroups = ["search", "status"];
    private static readonly HashSet<string> ReadingWords = ["get", "list", "search", "read", "find", "fetch", "view", "show", "describe", "query"];
    private static readonly HashSet<string> ChangingWords = new(
        ("create update delete write edit move push merge add remove close replace insert upsert execute exec apply send post reply comment " +
         "upload submit approve trigger start stop rename archive copy save patch cancel publish deploy").Split(' '));

    // As a later word these name a thing, like a workflow run
    private static readonly HashSet<string> ChangingFirstWords = ["run", "set"];

    private static readonly HashSet<string> BranchListing = ["--list", "-l", "--contains", "--merged", "--no-merged"];
    private static readonly HashSet<string> BranchOptions = ["--show-current", "--verbose"];
    private static readonly HashSet<string> BranchValueOptions = ["--format", "--sort"];
    private static readonly HashSet<string> TagListing = ["--list", "-l", "--contains", "--points-at"];
    private static readonly HashSet<string> ConfigReading = ["--get", "--get-all", "--get-regexp", "--list", "-l"];

    public static bool Reads(GitCommand git)
    {
        var words = git.Call.Arguments;
        if (words.Any(w => w.Text.StartsWith("--ou", StringComparison.Ordinal))) return false;
        var rest = words.SkipWhile(w => w.Text != git.Subcommand).Skip(1).Select(w => w.Text).ToList();
        return git.Subcommand switch
        {
            // A refspec with a target moves a branch
            "fetch" => !words.Any(w => w.Dynamic || w.Text.Contains(':') || w.Text.StartsWith("--std", StringComparison.Ordinal)),
            // Its target is judged as a path
            "clone" or "" => true,
            "branch" => ListsBranches(rest),
            "tag" => rest.Count == 0 || rest.Any(w => TagListing.Contains(w.Split('=')[0])),
            "remote" => rest.SkipWhile(w => w is "-v" or "--verbose").FirstOrDefault() is null or "show" or "get-url",
            "worktree" => rest is ["list", ..],
            "stash" => rest is ["list" or "show", ..],
            "reflog" => rest.FirstOrDefault() is null or "show",
            "config" => rest.Any(ConfigReading.Contains) || rest.FirstOrDefault() is "get" or "list",
            "count-objects" => true,
            _ => git.OnlyReads || GitReaders.Contains(git.Subcommand),
        };
    }

    private static bool ListsBranches(List<string> words)
    {
        var listing = words.Any(w => BranchListing.Contains(w.Split('=')[0]));
        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            var name = word.Split('=')[0];
            if (BranchValueOptions.Contains(name)) i += name == word ? 1 : 0;
            else if (word.StartsWith('-') ? !(BranchListing.Contains(name) || BranchOptions.Contains(word) || IsListingLetters(word)) : !listing) return false;
        }

        return true;
    }

    private static bool IsListingLetters(string word) => word.Length > 1 && word[1..].All("arvl".Contains);

    public static bool Reads(GhCommand gh)
    {
        if (gh.Api is { } api) return !api.IsWrite;
        if (gh.Group.Length == 0 || GhGroups.Contains(gh.Group)) return true;
        // Only the repo may stand between group and verb
        var words = gh.Call.Arguments.Skip(1).Select(w => w.Text).ToList();
        while (words is [var option, ..] && (option.StartsWith("-R", StringComparison.Ordinal) || option.StartsWith("--repo", StringComparison.Ordinal)))
            words = words.Skip(option is "-R" or "--repo" ? 2 : 1).ToList();
        return words is [var verb, ..] && GhVerbs.Contains(verb);
    }

    public static bool Reads(string tool)
    {
        if (McpToolName.TryParse(tool, out var mcp) && mcp.Server == OwnServer) return true;
        var words = Words(tool);
        return words is [var first, ..] && (ReadingWords.Contains(first) || ReadingWords.Contains(words[^1]))
               && !ChangingFirstWords.Contains(first) && !words.Any(ChangingWords.Contains);
    }

    // The words of a tool name without its server, in snake, kebab or camel case
    public static List<string> Words(string tool)
    {
        var name = tool.Split("__", 3) is [_, _, var rest] ? rest : string.Empty;
        return NameWord().Matches(name).Select(match => match.Value.ToLowerInvariant()).ToList();
    }

    [GeneratedRegex(@"[A-Z]?[a-z0-9]+|[A-Z]+(?![a-z])", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex NameWord();
}
