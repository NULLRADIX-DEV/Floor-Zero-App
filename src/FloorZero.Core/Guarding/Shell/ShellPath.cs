using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

public enum PathKind { Path, NoFile, Unrooted, UnknownFolder, Denied, Network }

public readonly record struct PathResult(PathKind Kind, string? Path = null, string? Hint = null);

public static partial class ShellPath
{
    public static PathResult Resolve(string text, string? folder)
    {
        if (text.Length == 0 || text.Contains('\0')) return Bad(PathKind.Denied, "Leerer Pfad");
        if (text.StartsWith('~') && Leaves(text.Replace('\\', '/'))) return Escapes("~");
        text = GuardPath.ExpandHome(text);
        if (!OperatingSystem.IsWindows())
            return text.StartsWith("/dev/", StringComparison.Ordinal) && !Leaves(text) ? Bad(PathKind.NoFile, "Keine Datei") : Combine(text, folder);
        return Windows(text, folder);
    }

    public static IEnumerable<string> Parts(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var drive = text[i] == ':' && i - start == 1 && char.IsAsciiLetter(text[start]) && i + 1 < text.Length && text[i + 1] is '/' or '\\';
            if (!(text[i] is '=' or ',' || text[i] == ':' && !drive)) continue;
            if (i > start) yield return text[start..i];
            start = i + 1;
        }

        if (start < text.Length) yield return text[start..];
    }

    public static bool ScpLike(string text)
    {
        var colon = text.IndexOf(':');
        return colon > 1 && char.IsAsciiLetterOrDigit(text[0]) && !text.Contains("://", StringComparison.Ordinal) && text[..colon].All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '@');
    }

    private static PathResult Windows(string text, string? folder)
    {
        var path = text;
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal) && Drive().IsMatch(path[4..])) path = path[4..];
        else if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
            return OptionLike().IsMatch(path) ? Bad(PathKind.NoFile, "Keine Datei") : Bad(PathKind.Network, "Netzwerk- und Gerätepfade sind nicht erlaubt, benutze einen Pfad mit Laufwerk");
        if (path[0] == '\\' && folder is [_, ':', ..]) path = folder[..2] + path;
        if (path[0] is '/' or '\\')
        {
            var unix = path.Replace('\\', '/');
            if ((unix.StartsWith("/dev/", StringComparison.Ordinal) || unix.StartsWith("/tmp/", StringComparison.Ordinal)) && Leaves(unix)) return Escapes("/dev oder /tmp");
            if (unix.StartsWith("/dev/", StringComparison.Ordinal)) return Bad(PathKind.NoFile, "Keine Datei");
            var bash = GitBash().Match(unix);
            if (bash.Success) path = $"{char.ToUpperInvariant(bash.Groups[1].Value[0])}:\\{bash.Groups[2].Value.Replace('/', '\\')}";
            else if (unix == "/tmp" || unix.StartsWith("/tmp/", StringComparison.Ordinal)) path = Path.Combine(Path.GetTempPath(), unix[4..].TrimStart('/'));
            else return Bad(PathKind.Unrooted, "Pfade ohne Laufwerk sind nicht lesbar, schreibe zum Beispiel /c/projekt/datei");
        }

        var start = path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' ? 2 : 0;
        if (path.IndexOf(':', start) >= 0) return Bad(PathKind.Denied, "Doppelpunkte im Pfad (Datenströme) sind nicht erlaubt");
        if (start == 2 && !Path.IsPathFullyQualified(path)) return Bad(PathKind.Denied, "Laufwerk ohne Pfad ist nicht lesbar");
        return Combine(path, folder);
    }

    private static PathResult Escapes(string start) => Bad(PathKind.Network, $"Der Pfad verlässt {start} mit .., schreibe ihn aus, zum Beispiel /c/projekt/datei");

    private static bool Leaves(string path)
    {
        var level = 0;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            level += part == ".." ? -1 : 1;
            if (level <= 0) return true;
        }

        return false;
    }

    private static PathResult Combine(string path, string? folder)
    {
        try
        {
            if (Path.IsPathFullyQualified(path)) return new PathResult(PathKind.Path, Path.GetFullPath(path));
            if (path.StartsWith('/') || folder is null) return Bad(PathKind.UnknownFolder, "Der aktuelle Ordner ist nicht bekannt, benutze einen vollständigen Pfad");
            return new PathResult(PathKind.Path, Path.GetFullPath(path, folder));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Bad(PathKind.Denied, "Dieser Pfad ist nicht lesbar");
        }
    }

    private static PathResult Bad(PathKind kind, string hint) => new(kind, null, hint);

    [GeneratedRegex(@"^(?:\\\\|[\\/]{2}[^\\/]+)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex OptionLike();

    [GeneratedRegex(@"^[A-Za-z]:[\\/]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Drive();

    [GeneratedRegex(@"^/(?:cygdrive/|mnt/)?([A-Za-z])(?:/(.*))?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex GitBash();
}
