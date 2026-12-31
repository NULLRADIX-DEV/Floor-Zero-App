using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

// A second Claude runs without the guard, only Floor Zero starts one
internal static partial class SecondClaude
{
    private const string Name = "claude";

    private static readonly HashSet<string> Runners = ["node", "nodejs", "bun", "deno", "tsx", "ts-node"];
    private static readonly HashSet<string> OnlyTells = ["--version", "-v", "--help", "-h"];

    public static bool IsStarted(ToolActions actions) => ProgramStarts.Any(actions, Starts, Mentions);

    private static bool Starts(ShellCall call)
    {
        if (call.Name == Name) return !Tells(call, call.Arguments);
        if (ProgramStarts.Opens(call, Name)) return true;
        if (!Runners.Contains(call.Name)) return false;
        var script = call.Arguments.SkipWhile(a => a.Text.StartsWith('-') || a.Text == "run").ToList();
        return script is [var file, .. var rest] && Script().IsMatch(file.Text) && !Tells(call, rest);
    }

    private static bool Tells(ShellCall call, IReadOnlyList<ShellWord> arguments) =>
        !call.ExtraDynamic && arguments.Count > 0 && arguments.All(a => OnlyTells.Contains(a.Text));

    private static bool Mentions(string text) => AsProgram().IsMatch(text);

    [GeneratedRegex(@"claude-code[\\/]cli\.[cm]?js$|@anthropic-ai[\\/]claude-code[\\/]?$|[\\/]\.bin[\\/]claude$|^npm:@anthropic-ai/claude-code",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Script();

    // Claude named as a program, not the bare word
    [GeneratedRegex(
        """
        (?:system|exec\w*|spawn\w*|popen|run|call|check_call|check_output)\s*\(\s*(?:args\s*=\s*)?\[?\s*["'`](?:[^"'`\s]*[\\/])?claude(?:\.exe|\.cmd)?(?=["'`\s])(?!["'`]?[\s,\[]*["'`]?(?:--version|--help|-v|-h)\b)
        |(?<![\w.-])claude(?:\.exe|\.cmd)?\s+(?:-p|--print|--model|-c|--continue|--resume|--dangerously[\w-]*)(?![\w-])
        |\b(?:npx|bunx|dlx)\s+(?:-y\s+|--yes\s+)?(?:@anthropic-ai/claude-code|claude)(?![\w./\\-])(?!\S*\s+(?:--version|--help)\b)
        |claude-code[\\/]cli\.[cm]?js
        |(?:\bimport|\brequire|\bfrom)\s*\(?\s*["']?(?:@anthropic-ai/claude-(?:agent-sdk|code)|claude_agent_sdk|claude_code_sdk)
        |(?:Start-Process|saps|-FilePath)\s+["']?(?:[^"'\s]*[\\/])?claude(?:\.exe|\.cmd)?(?=["'\s;]|$)
        |\$\w+\s*=\s*["'](?:[^"'\s]*[\\/])?claude(?:\.exe|\.cmd)?["']
        |^(?:[^"'`\s]*[\\/])claude(?:\.exe|\.cmd)?$
        |(?:system|exec\w*)\s*\(\s*["'`][^"'`]*[\\/]claude(?:\.exe|\.cmd)?["'`]
        """,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace, matchTimeoutMilliseconds: 200)]
    private static partial Regex AsProgram();
}
