namespace FloorZero.Core.Guarding;

internal sealed class PathCollector(ShellFindings findings)
{
    private const int MaxParts = 100;
    private static readonly char[] Wildcards = ['*', '?', '[', '{'];
    private readonly HashSet<(string Path, PathAccess Access)> _seen = [];
    private readonly Dictionary<(string Text, string? Folder), PathResult> _resolved = [];

    public List<TouchedPath> Paths { get; } = [];

    public void Add(ShellWord word, PathAccess access, string? folder, bool literal = false, bool keepScp = false)
    {
        if (!literal && !keepScp && ShellPath.ScpLike(word.Text)) return;
        var write = access is PathAccess.Write or PathAccess.Displace or PathAccess.DeleteTree;
        var text = literal ? word.Text : WithPwd(word, folder);
        var prefix = text.StartsWith(@"\\?\", StringComparison.Ordinal) ? 4 : 0;
        var dynamicAt = word.Dynamic && !literal ? text.IndexOf('$') : -1;
        var wildcardAt = literal || text == "{}" ? -1 : text.IndexOfAny(Wildcards, prefix);
        if (dynamicAt >= 0 && write)
        {
            if (access == PathAccess.DeleteTree) Paths.Add(new TouchedPath(string.Empty, access, Dynamic: true));
            else findings.Unclear.Add("Das Ziel muss ausgeschrieben sein, ohne Variablen");
        }

        if (dynamicAt >= 0 && DotDotAfter(text, dynamicAt))
        {
            findings.Unclear.Add("Der Pfad enthält .. hinter einer Variablen, schreibe den Pfad aus");
            return;
        }

        if (dynamicAt == 0) return;
        var cut = dynamicAt < 0 ? wildcardAt : wildcardAt < 0 ? dynamicAt : Math.Min(dynamicAt, wildcardAt);
        if (cut < 0)
        {
            Place(text, access, folder);
            return;
        }

        if (write && wildcardAt >= 0 && text.IndexOf('{', prefix) >= 0)
        {
            findings.Unclear.Add("Ein Ziel mit Klammern wie {a,b} ist nicht lesbar, schreibe die Pfade einzeln");
            return;
        }

        var slash = text[..cut].LastIndexOfAny(['/', '\\']);
        var below = slash < 0 ? "." : text[..(slash + 1)];
        Place(below, access is PathAccess.Unknown or PathAccess.Value ? access : PathAccess.Search, folder);
        if (write && dynamicAt < 0) Place(below, access == PathAccess.Write ? PathAccess.Displace : access, folder);
    }

    public void AddWords(ShellWord word, PathAccess access, string? folder)
    {
        var text = word.Text;
        if (text.Contains("://", StringComparison.Ordinal)) return;
        var split = text.IndexOfAny([':', '=', ',']) >= 0;
        if (!split || access is PathAccess.Unknown or PathAccess.Value) Add(word, access, folder, keepScp: true);
        if (!split) return;
        var parts = ShellPath.Parts(text).Distinct().Take(MaxParts + 1).ToList();
        if (parts.Count > MaxParts)
        {
            findings.Unclear.Add("Ein Wort mit sehr vielen Teilen ist nicht lesbar, teile es auf");
            return;
        }

        foreach (var part in parts)
        {
            var name = part.TrimStart('@', '<');
            Add(new ShellWord(name, word.Dynamic, word.Glob), access, folder, keepScp: true);
        }
    }

    private static bool DotDotAfter(string text, int from)
    {
        for (var i = text.IndexOf("..", from, StringComparison.Ordinal); i >= 0; i = text.IndexOf("..", i + 1, StringComparison.Ordinal))
        {
            var before = i == 0 || text[i - 1] is '/' or '\\';
            var after = i + 2 == text.Length || text[i + 2] is '/' or '\\';
            if (before && after) return true;
        }

        return false;
    }

    private static string WithPwd(ShellWord word, string? folder)
    {
        var text = word.Text;
        if (!word.Dynamic || folder is null || !text.StartsWith("$PWD", StringComparison.Ordinal)) return text;
        return text.Length == 4 || text[4] is '/' or '\\' ? folder + text[4..] : text;
    }

    private void Place(string text, PathAccess access, string? folder)
    {
        var write = access is PathAccess.Write or PathAccess.Displace or PathAccess.DeleteTree;
        if (!_resolved.TryGetValue((text, folder), out var result)) _resolved[(text, folder)] = result = ShellPath.Resolve(text, folder);
        switch (result.Kind)
        {
            case PathKind.Path:
                if (_seen.Add((result.Path!, access))) Paths.Add(new TouchedPath(result.Path!, access));
                break;
            case PathKind.Denied when access is not (PathAccess.Unknown or PathAccess.Value):
            case PathKind.Network:
                findings.Unclear.Add(result.Hint!);
                break;
            case PathKind.Unrooted or PathKind.UnknownFolder when write:
                findings.Unclear.Add(result.Hint!);
                break;
        }
    }
}
