using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

public sealed record UnseenFile(string Name, string Why);

internal sealed record NamedFiles(List<string> Found, List<string> Running, List<UnseenFile> Unseen, bool StartsCode, bool TooLong, int Looks = 0, bool TooMany = false);

// The files a command names without calling them by path, however it starts them
internal static partial class NamedScripts
{
    private const string NotFound = "nicht gefunden";
    private const string NotReadable = "nicht lesbar";

    // No path is longer
    private const int MaxWord = 1000;
    private const int MaxVariants = 8;
    private const int MaxRounds = 16;
    private const int MaxLooks = 2000;
    private const int MaxFolders = 8;

    private static readonly string[] Omitted = [".ps1", ".psm1", ".cmd", ".bat", ".js", ".py"];

    // Installed programs would be hashed otherwise, so these count in the work folder only
    private static readonly string[] Local = [".exe", ".com"];

    private static readonly char[] Delimiters = [' ', '\t', '\r', '\n', '"', '\'', ';', '|', '&', '(', ')', '{', '}', '<', '>'];

    private static readonly HashSet<string> Starters = new(
        ["pwsh", "powershell", "cmd", "python", "py", "node", "nodejs", "ruby", "perl", "php", "bash", "sh", "deno", "bun", "tsx", "ts-node",
            "vite-node", "java", "dotnet", "uv", "pipx", "start-process", "start", "saps", "import-module", "ipmo", "invoke-pester",
            "invoke-expression", "iex", "invoke-command", "icm", ".", "&"],
        StringComparer.OrdinalIgnoreCase);

    // Keys and passwords are never opened
    private static readonly HashSet<string> Secrets = new(
        ["id_rsa", "id_dsa", "id_ecdsa", "id_ed25519", "credentials", ".credentials.json", ".claude.json", ".netrc", ".git-credentials"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly string[] SecretEndings = [".pem", ".key", ".pfx", ".p12", ".ppk"];

    private static readonly string[] SecretFolders = [".ssh", ".aws", ".gnupg"];

    private static readonly HashSet<string> FolderWords = new(["cd", "chdir", "sl", "set-location", "pushd", "push-location"], StringComparer.OrdinalIgnoreCase);

    // They may stand between a starter and its file
    private static readonly HashSet<string> Between = new(["/c", "/k", "run", "exec", "bypass", "unrestricted", "remotesigned"], StringComparer.OrdinalIgnoreCase);

    public static NamedFiles Find(string text, IReadOnlyList<ShellToken> tokens, IReadOnlyList<string?> folders)
    {
        var words = Words(tokens).ToList();
        var variables = words.Where(word => !word.Dynamic && word.Text.Length <= MaxWord).Select(word => Assignment().Match(word.Text)).Where(match => match.Success)
            .ToLookup(match => match.Groups[1].Value, match => match.Groups[2].Value, StringComparer.OrdinalIgnoreCase);
        var tooLong = false;

        // Backticks only escape, the name behind them is the same
        var typed = Unit().Matches(text.Replace("`", string.Empty))
            .Select(match => match.Groups["quoted"] is { Success: true } quoted ? quoted.Value : match.Value).ToList();
        List<string> Prepared(IEnumerable<string> raw) =>
        [
            .. raw.SelectMany(unit => unit.Length <= MaxWord ? [unit] : Split(unit))
                .Where(unit =>
                {
                    var fits = unit.Length <= MaxWord;
                    tooLong |= !fits && IsNamed(unit);
                    return fits;
                })
                .SelectMany(unit => Filled(unit, variables))
                .Where(unit => !unit.Contains("://", StringComparison.Ordinal))
                .SelectMany(ShellPath.Parts),
        ];

        var ordered = Prepared(typed);
        var units = ordered.Concat(Prepared(words.Select(word => word.Text))).Distinct().ToList();

        var looks = 0;
        var tooMany = false;
        bool Counted(string path, Func<string, bool> exists)
        {
            if (looks >= MaxLooks)
            {
                tooMany = true;
                return false;
            }

            looks++;
            return exists(path);
        }

        // Only a folder the text changes to may be the one a script starts in
        var bases = folders.ToList();
        bases.AddRange(Named(ordered.SelectMany(Split).ToList()).SelectMany(name => Resolved(name, folders))
            .Distinct().Where(path => Counted(path, Directory.Exists)).Take(MaxFolders).ToList());

        var root = Root(folders[0]);
        // Each name is looked up once
        Dictionary<string, List<string>> seen = [];
        List<string> Look(string name) => seen.TryGetValue(name, out var known) ? known : seen[name] = Resolved(name, bases)
            .Where(path => Counted(path, File.Exists))
            .Where(path => !IsLocal(path) || root is not null && GuardPath.IsInside(path, root, new LinkCache()))
            .ToList();
        List<string> AsWritten(string word) => word.Length <= MaxWord && (IsNamed(word) || IsLocal(word)) ? Look(word) : [];
        // Without an ending only what a program starts counts: the file itself or the one the program would pick
        List<string> AsStarted(string word) =>
            word.Length > MaxWord || word.All(c => c == '.') || Path.GetExtension(word).Length > 0
                ? AsWritten(word)
                : [.. Omitted.Select(omitted => word + omitted).Prepend(word).SelectMany(Look)];

        List<string> found = [];
        List<string> missing = [];
        foreach (var unit in units)
        {
            var whole = AsWritten(unit);
            if (whole.Count > 0) found.AddRange(whole);
            else
            {
                foreach (var word in Split(unit).Select(Trimmed))
                {
                    var files = AsWritten(word);
                    if (files.Count > 0) found.AddRange(files);
                    else if (IsNamed(word)) missing.Add(word);
                }
            }
        }

        var sequence = ordered.SelectMany(unit => unit == "&" || AsWritten(unit).Count > 0 ? [unit] : Split(unit).Select(Trimmed)).ToList();
        var running = Started(sequence, AsStarted);
        var unseen = missing.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => new UnseenFile(name, bases.All(folder => ShellPath.Resolve(name, folder).Kind == PathKind.Path) ? NotFound : NotReadable));
        return new NamedFiles(found.Concat(running).Distinct().ToList(), running, unseen.ToList(), sequence.Any(IsStarter), tooLong, looks, tooMany);
    }

    public static bool IsSecret(string path) =>
        Secrets.Contains(Path.GetFileName(path))
        || SecretEndings.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
        || path.Split('/', '\\').Any(part => SecretFolders.Contains(part, StringComparer.OrdinalIgnoreCase));

    public static UnseenFile Closed(string path) => new(Path.GetFileName(path), "wird nicht gezeigt");

    private static bool IsLocal(string path) => Local.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    // The words that stand where a folder to work in is named
    private static IEnumerable<string> Named(IReadOnlyList<string> words) =>
        words.Where((_, i) => i > 0 && (FolderWords.Contains(words[i - 1]) || words[i - 1].StartsWith("-w", StringComparison.OrdinalIgnoreCase))).Distinct();

    public static UnseenFile Unreadable(string path) => new(path, NotReadable);

    // Only the file that stands right behind a program that runs it
    private static List<string> Started(List<string> words, Func<string, List<string>> look)
    {
        List<string> running = [];
        var starter = false;
        foreach (var word in words)
        {
            if (starter) running.AddRange(look(word));
            if (word.StartsWith('-') || Between.Contains(word)) continue;
            starter = IsStarter(word);
        }

        return running;
    }

    private static bool IsStarter(string word) => Starters.Contains(word) || Starters.Contains(ProgramName.Of(word));

    private static string[] Split(string unit) => unit.Split(Delimiters, StringSplitOptions.RemoveEmptyEntries);

    // Windows ignores dots at the end of a name
    private static string Trimmed(string word) => word.TrimEnd('.') is { Length: > 0 } trimmed && trimmed[^1] is not ('/' or '\\') ? trimmed : word;

    private static bool IsNamed(string word) => CalledFile.IsStartable(word);

    private static IEnumerable<string> Resolved(string unit, IEnumerable<string?> folders) =>
        folders.Select(folder => ShellPath.Resolve(unit, folder).Path).OfType<string>().Distinct();

    // The folder of the call may lie inside the work folder
    private static string? Root(string? folder)
    {
        for (var at = folder; at is not null; at = Path.GetDirectoryName(at))
        {
            var git = Path.Combine(at, ".git");
            if (File.Exists(git) || Directory.Exists(git)) return at;
        }

        return folder;
    }

    private static IEnumerable<ShellToken> Words(IEnumerable<ShellToken> tokens) =>
        tokens.SelectMany(token => (token.Substitutions ?? []).SelectMany(Words).Prepend(token)).Where(token => token.Kind == TokenKind.Word);

    // A variable written out in the same text stands for each of its values, in rounds and never by calling itself
    private static List<string> Filled(string unit, ILookup<string, string> variables)
    {
        List<string> variants = [unit];
        for (var round = 0; round < MaxRounds; round++)
        {
            var next = variants.SelectMany(variant => Substituted(variant, variables)).Distinct().Take(MaxVariants).ToList();
            if (next.SequenceEqual(variants)) break;
            variants = next;
        }

        return variants;
    }

    private static IEnumerable<string> Substituted(string unit, ILookup<string, string> variables)
    {
        var match = Variable().Matches(unit).FirstOrDefault(m => m.Groups[1].Value.Equals("PWD", StringComparison.OrdinalIgnoreCase) || variables.Contains(m.Groups[1].Value));
        if (match is null) return [unit];
        var name = match.Groups[1].Value;
        var values = variables.Contains(name) ? variables[name] : ["."];
        return values.Where(value => !value.Contains('$')).Distinct().Take(MaxVariants)
            .Select(value => unit[..match.Index] + value + unit[(match.Index + match.Length)..])
            .Where(filled => filled.Length <= MaxWord)
            .DefaultIfEmpty(unit);
    }

    [GeneratedRegex("""
        "(?<quoted>[^"]*)"|'(?<quoted>[^']*)'|[^\s"';|&(){}<>]+|(?<![&>])&(?!&)
        """, RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Unit();

    [GeneratedRegex(@"^([A-Za-z_]\w*)=(.+)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Assignment();

    [GeneratedRegex(@"\$\{?(?:env:)?([A-Za-z_]\w*)\}?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 200)]
    private static partial Regex Variable();
}
