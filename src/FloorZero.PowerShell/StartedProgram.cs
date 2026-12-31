using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

// A program that only starts another one is judged by the one it starts
internal static class StartedProgram
{
    private static readonly HashSet<string> Runners = ["tsx", "ts-node", "vite-node"];

    // Why a call never stands, null when it may
    public static string? Why(string program, IReadOnlyList<ShellWord> words)
    {
        foreach (var (name, arguments) in Chain(program, words))
        {
            if (RunsElsewhere.Is(name, arguments))
                return $"Claude möchte {RunsElsewhere.Place(name)} einen Befehl ausführen ({name}).\nDer Wächter kann nicht prüfen, was er dort tut.";
            if (StartsFile(name, arguments))
                return $"Claude möchte eine Datei mit Befehlen starten ({name}).\nDer Wächter kann nicht prüfen, was darin passiert.";
        }

        return null;
    }

    // The program itself and what stands behind helpers like rtk, timeout or npx
    private static IEnumerable<(string Name, IReadOnlyList<ShellWord> Words)> Chain(string program, IReadOnlyList<ShellWord> words)
    {
        var findings = new ShellFindings();
        try
        {
            new ShellExpander(findings).Expand(new ShellCall(program, words), 0);
        }
        catch (UnclearException)
        {
            // The rules say why
        }

        return findings.Calls.Select(call => (call.Name, call.Arguments)).Prepend((program, words));
    }

    // Only where the argument is run, others just read or note it
    private static bool StartsFile(string program, IReadOnlyList<ShellWord> words)
    {
        if (!words.Any(word => CalledFile.IsStartable(word.Text))) return false;
        var first = words[0].Text.ToLowerInvariant();
        return program switch
        {
            "uv" or "pipx" => first == "run",
            "dotnet" => first is "run" or "exec" || CalledFile.IsStartable(first),
            "invoke-pester" => true,
            _ => Runners.Contains(program),
        };
    }
}
