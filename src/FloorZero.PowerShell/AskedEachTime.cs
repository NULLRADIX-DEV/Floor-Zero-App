using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

internal static class AskedEachTime
{
    private static readonly HashSet<string> RunsText =
    [
        "invoke-expression", "invoke-command", "start-process", "start-job", "start-threadjob", "invoke-item", "add-type", "new-object",
        "import-module", "set-alias", "new-alias", "import-alias", "new-psdrive", "invoke-cimmethod", "invoke-wmimethod", "set-wmiinstance",
        "invoke-history", "new-service", "set-service", "set-executionpolicy", "new-pssession", "enter-pssession", "connect-pssession",
        "set-item", "set-variable", "new-variable", "new-module", "trace-command", "measure-command", "get-command",
    ];

    private static readonly HashSet<string> Programs =
    [
        "cmd", "powershell", "pwsh", "powershell_ise", "wsl", "bash", "sh", "dash", "zsh", "ksh", "rundll32", "regsvr32", "mshta", "wscript",
        "cscript", "msiexec", "reg", "regedit", "schtasks", "at", "sc", "net", "netsh", "bcdedit", "diskpart", "format", "vssadmin", "wmic",
        "bitsadmin", "runas", "forfiles", "explorer", "conhost", "wt",
    ];

    // Words the Bash parser reads as its own, the rules would see something else
    private static readonly HashSet<string> BashWords =
    [
        .. ShellParser.ControlWords, .. ForbiddenVariables.Unreadable, .. ShellExpander.ReservedWords,
        "in", "{", "}", "[", "[[", "export", "source", ".", "cd", "pushd", "popd", "dirs", "eval", "exec", "command", "builtin", "trap", "alias",
    ];

    private static readonly HashSet<string> Harmless = ["clear-host", "clear-variable", "remove-variable"];

    private static readonly string[] Deletes = ["remove-", "clear-", "uninstall-", "reset-", "format-volume", "initialize-disk"];

    public static string? Reason(string fullName)
    {
        var program = ProgramName.Of(fullName);
        if (RunsText.Contains(fullName) || fullName.StartsWith("register-", StringComparison.Ordinal)) return $"Claude möchte etwas starten ({fullName}).\nDer Wächter kann nicht prüfen, was dabei passiert.";
        if (fullName is "stop-computer" or "restart-computer") return $"Claude möchte den Rechner herunterfahren oder neu starten ({fullName}).";
        if (Programs.Contains(program)) return $"Claude möchte ein Programm nutzen, das eigene Befehle ausführt oder Windows ändert ({program}).\nDer Wächter kann nicht prüfen, was dabei passiert.";
        if (Interpreters.IsInterpreter(program)) return $"Claude möchte Programmcode ausführen ({program}).\nDer Wächter kann ihn nicht prüfen.";
        if (BashWords.Contains(program)) return $"Claude möchte {program} benutzen.\nDer Wächter kann das nicht sicher einordnen.";
        var deletes = !Harmless.Contains(fullName) && Deletes.Any(verb => fullName.StartsWith(verb, StringComparison.Ordinal));
        return deletes ? $"Claude möchte etwas löschen ({fullName})." : null;
    }
}
