namespace FloorZero.Core.Guarding;

// The ways a command starts a program that no agent starts
internal static class ProgramStarts
{
    private static readonly HashSet<string> Shells = ["bash", "sh", "dash", "zsh", "ksh"];

    // Commands that hand text on are judged by their words
    public static bool Any(ToolActions actions, Func<ShellCall, bool> starts, Func<string, bool> names) =>
        actions.Calls.Any(call => starts(call) || HandsCode(call) && call.Arguments.Any(a => names(a.Text)))
        || actions.Code.Any(names)
        || actions.PowerShell is { EachTime.Count: > 0 } && actions.Texts.Any(names);

    public static bool Opens(ShellCall call, string name) =>
        call.Name == "start" && call.Arguments.Any(a => !a.Text.Contains("://", StringComparison.Ordinal) && ProgramName.Of(a.Text) == name);

    private static bool HandsCode(ShellCall call) =>
        call.Arguments.Any(a => Interpreters.IsInline(call.Name, a.Text) || Shells.Contains(call.Name) && a.Text is ['-', .., 'c'] or "-c");
}
