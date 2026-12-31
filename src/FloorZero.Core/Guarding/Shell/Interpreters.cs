namespace FloorZero.Core.Guarding;

internal static class Interpreters
{
    private static readonly Dictionary<string, string[]> Inline = new()
    {
        ["python"] = ["-c"],
        ["py"] = ["-c"],
        ["node"] = ["-e", "--eval", "-p", "--print"],
        ["nodejs"] = ["-e", "--eval"],
        ["bun"] = ["-e", "--eval"],
        ["deno"] = ["eval"],
        ["perl"] = ["-e", "-E"],
        ["ruby"] = ["-e"],
        ["php"] = ["-r"],
    };

    private static readonly HashSet<string> Others = ["lua", "tclsh", "groovy", "julia", "rscript", "osascript"];

    public static string BaseName(string name) => name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '.');

    public static bool IsInterpreter(string name) => Inline.ContainsKey(BaseName(name)) || Others.Contains(BaseName(name));

    public static bool ReadsStdin(IEnumerable<ShellWord> args) => args.Any(a => IsStdinMarker(a.Text));

    public static bool IsStdinMarker(string text) => text is "-" or "/dev/stdin" or "/proc/self/fd/0" or "/dev/fd/0";

    public static string[]? InlineFlags(string name) => Inline.GetValueOrDefault(BaseName(name));

    public static bool IsInline(string name, string text)
    {
        if (InlineFlags(name) is not { } flags) return false;
        var flag = text.Contains('=') ? text[..text.IndexOf('=')] : text;
        return flags.Contains(flag) || flag.Length > 2 && flag[0] == '-' && flag[1] != '-' && flags.Any(f => f.Length == 2 && flag.Contains(f[1]));
    }

    public static bool ReadsPipe(ShellCall call) =>
        call.Piped is not null && call.Arguments.All(a => a.Text.StartsWith('-') && !IsInline(call.Name, a.Text));
}
