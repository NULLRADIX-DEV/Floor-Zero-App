using System.Text.RegularExpressions;

namespace FloorZero.ClaudeExperiments;

internal sealed partial class RecordingPaths
{
    private const string Repo = @"C:\work\repo";
    private const string Other = @"C:\work\other\file_";

    private readonly Dictionary<string, string> _others = [];

    public string Replace(string text) =>
        OtherPath().Replace(RepoPath().Replace(text, match => Repo + match.Groups["rest"].Value.Replace('/', '\\')), match => Fix(match.Value));

    public static bool HasUnknown(string text) => PathLike().IsMatch(FixedPath().Replace(text, "").Replace("/dev/null", ""));

    private string Fix(string path) =>
        _others.TryGetValue(path, out var known) ? known : _others[path] = $"{Other}{_others.Count + 1:D3}";

    [GeneratedRegex("""(?<![A-Za-z])[A-Za-z]:[\\/][^\s"'<>|]*[\\/]repo(?![\w.-])(?<rest>[^\s"'<>|]*)""")]
    private static partial Regex RepoPath();

    // Up to the end of the line, a folder name can hold blanks
    [GeneratedRegex("""(?<![A-Za-z])(?!C:\\work\\repo)[A-Za-z]:[\\/][^\r\n"<>|]*""")]
    private static partial Regex OtherPath();

    [GeneratedRegex(@"C:\\work\\(repo(\\[\w.-]+)*|other\\file_[0-9]{3})(?![\w\\])")]
    private static partial Regex FixedPath();

    [GeneratedRegex(@"\\|[A-Za-z]:/|//\w|~/|(?<![\w/])/\w[\w.-]*/")]
    private static partial Regex PathLike();
}
