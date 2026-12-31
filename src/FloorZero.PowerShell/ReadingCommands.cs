using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

// The programs that only read; cmdlets say so in the table
internal static class ReadingCommands
{
    private static readonly HashSet<string> Names =
    [
        "git status", "git log", "git diff", "git show", "git ls-files", "git ls-tree", "git rev-parse", "git rev-list", "git blame",
        "git describe", "git shortlog", "git merge-base",
    ];

    // Git takes shortened options, so beginnings count
    private static readonly string[] Writing = ["--ou", "--ext", "--textc", "--show-s"];

    // Only before the subcommand they point git somewhere else
    private static readonly string[] Redirecting = ["--exec-path", "--git-dir", "--work-tree"];

    public static bool Passes(string kind, IReadOnlyList<string> words) =>
        Names.Contains(kind)
        && !words.Any(word => StartsWithAny(word, Writing) || word.Contains("%G", StringComparison.Ordinal))
        && !BeforeSubcommand(words).Any(word => StartsWithAny(word, Redirecting));

    private static bool StartsWithAny(string word, string[] starts) => starts.Any(start => word.StartsWith(start, StringComparison.Ordinal));

    private static IEnumerable<string> BeforeSubcommand(IReadOnlyList<string> words)
    {
        var rest = OptionReader.Read([.. words.Select(word => new ShellWord(word))], GitCommand.GlobalOptions, leadingOnly: true).Rest;
        return words.Take(words.Count - rest.Count);
    }
}
