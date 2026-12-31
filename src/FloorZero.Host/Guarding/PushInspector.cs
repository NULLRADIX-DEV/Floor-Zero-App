using System.ComponentModel;
using FloorZero.Core.Guarding;
using FloorZero.Core.Text;
using FloorZero.Engine;

namespace FloorZero.Host.Guarding;

// Sees the repo as it is before the call runs
public static class PushInspector
{
    private const string LfsPointer = "version https://git-lfs.github.com/spec/";

    // They read what a push prints and cannot make a commit
    private static readonly string[] Readers = ["cd", "echo", "printf", "true", "sleep", "set", "cat", "head", "tail", "grep", "wc", ""];

    public static async Task<GuardDecision?> InspectAsync(ToolRequest request, Func<string, CancellationToken, Task<RepoVerdict>> repoCheck, CancellationToken ct)
    {
        var actions = ToolInspector.Inspect(request);
        var pushes = actions.Git.Where(git => git.Push is not null).ToList();
        if (pushes.Count == 0) return null;
        if (!actions.Calls.All(IsAllowedBesidePush))
            return Decisions.Deny("push", "Push in einem eigenen Aufruf: daneben nur push, cd, lesende git-Befehle und Filter wie tail oder grep, ohne Dateien zu schreiben.");

        try
        {
            foreach (var push in pushes)
            {
                if (await FindAsync(push, repoCheck, ct) is { } found) return found;
            }

            return null;
        }
        catch (GitOutputTooLargeException)
        {
            return Decisions.Deny("push", "Der Push fügt mehr als 50 MB Text hinzu und wird nicht geprüft.");
        }
        catch (PushRefusedException refusal)
        {
            return Decisions.Deny("push", refusal.Message);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or IOException)
        {
            return Decisions.Deny("push", "Der Umfang des Push lässt sich nicht bestimmen.");
        }
    }

    private static bool IsAllowedBesidePush(ShellCall call) =>
        !call.Remote && call.Outputs.All(output => output.Text == "/dev/null") && (Readers.Contains(call.Name) || IsReadingGit(call));

    private static bool IsReadingGit(ShellCall call) =>
        call.Git is { } git && (git.Push is not null || git.OnlyReads)
                            && !call.Arguments.Any(a => a.Text.StartsWith("--ou", StringComparison.Ordinal));

    private static async Task<GuardDecision?> FindAsync(GitCommand push, Func<string, CancellationToken, Task<RepoVerdict>> repoCheck, CancellationToken ct)
    {
        var range = await PushRange.OfAsync(push, ct);
        if (push.Args.Has("-n", "--dry-run")) return null;
        // Remotes may have changed since the session started
        var verdict = await repoCheck(push.Folder!, ct);
        if (!verdict.Allowed) return Decisions.Deny("push", $"Der Push geht nicht: {verdict.Reason}");
        if (range is null) return null;
        foreach (var line in PushLog.AddedLines(await range.ReadLogAsync(ct)))
        {
            ct.ThrowIfCancellationRequested();
            var place = line.File is null ? "Commit-Nachricht" : $"Datei {SecretRedactor.Redact(line.File)}";
            var where = $"Commit {line.Commit[..10]}, {place}, Zeile {line.Number}";
            if (line.File is not null && line.Text.StartsWith(LfsPointer, StringComparison.Ordinal))
                throw new PushRefusedException($"LFS-Dateien werden noch nicht unterstützt: {where}.");
            if (line.Text.Length > SecretRedactor.MaxLength) throw new PushRefusedException($"Zeile zu lang, wird nicht geprüft: {where}.");
            // UTF-16 text has a zero byte beside every letter
            if (!SecretRedactor.ContainsSecret(line.Text.Replace("\0", string.Empty))) continue;
            return Decisions.Deny("secret", $"Der Push enthält ein Geheimnis: {where}. " +
                                  "Nimm es aus diesem Commit heraus, ein späterer Commit reicht nicht.");
        }

        return null;
    }
}
