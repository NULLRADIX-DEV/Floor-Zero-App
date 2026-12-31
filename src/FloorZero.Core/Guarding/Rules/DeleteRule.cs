namespace FloorZero.Core.Guarding.Rules;

public sealed class DeleteRule : IGuardRule
{
    private static readonly string[] BackupPrograms = ["restic", "borg"];
    private static readonly string[] BackupWipes = ["forget", "prune", "delete"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var reason = actions.Gh.Select(Irreversible).FirstOrDefault(r => r is not null)
                     ?? (actions.Git.Any(g => g.Push?.Rewrites == true) ? "Force-Push oder Löschen auf main oder master." : null)
                     ?? (actions.Docker.Any(d => d.DeletesVolumes) ? "Docker-Volumes werden gelöscht." : null)
                     ?? (actions.Calls.Any(c => BackupPrograms.Contains(c.Name) && c.Arguments.Any(a => BackupWipes.Contains(a.Text))) ? "Backups werden gelöscht." : null)
                     ?? (actions.Docker.Any(d => d.Prunes) ? "Docker löscht unbenutzte Daten." : null)
                     ?? (actions.Calls.Any(c => CloudCalls.Of(c) == CloudEffect.Deletes) ? "In der Cloud oder im Cluster wird etwas gelöscht." : null)
                     ?? (actions.Calls.Any(c => c.Remote && DeletesTree(c)) ? "Rekursives Löschen auf einem anderen Rechner oder im Container." : null)
                     ?? (actions.Calls.Any(SyncsAway) ? "rsync löscht Dateien auf oder für einen anderen Rechner." : null)
                     ?? (actions.Calls.Any(RunsUnread) ? "Auf einem anderen Rechner läuft ein Befehl, den der Wächter nicht lesen kann." : null)
                     ?? (actions.Calls.Any(c => c.DropsSql) ? "SQL löscht Datenbanken oder Tabellen." : null)
                     ?? (actions.Paths.Any(p => p.Access == PathAccess.DeleteTree && (p.Dynamic || !WritableAreas.Contains(p.Path, scope, actions.Links)))
                         ? "Rekursives Löschen außerhalb des Arbeitsordners."
                         : null);
        return reason is null ? null : Decisions.Ask("delete", reason);
    }

    // There the folder is never the work folder, so every recursive delete counts
    private static bool DeletesTree(ShellCall call)
    {
        if (call.Name == "find") return call.Arguments.Any(a => a.Text == "-delete");
        if (call.Name == "git") return call.Git?.Subcommand == "clean";
        if (call.Name == "rsync") return RemovesBySync(call);
        return FileProgramTable.Find(call.Name) is { Reach: Reach.Removes } program
               && (call.Below || OptionReader.Read(call.Arguments, program.Options).Has(program.RecursiveOptions));
    }

    private static bool RemovesBySync(ShellCall call) =>
        call.Arguments.Any(a => a.Text.StartsWith("--del", StringComparison.Ordinal) || a.Text == "--remove-source-files");

    private static bool SyncsAway(ShellCall call) =>
        call.Name == "rsync" && RemovesBySync(call) && call.Arguments.Any(a => ShellPath.ScpLike(a.Text) || a.Text.Contains("://", StringComparison.Ordinal));

    // fly and flyctl open a shell with their ssh command
    private static bool RunsUnread(ShellCall call) =>
        call.Name is "fly" or "flyctl" && CloudCalls.Commands(call) is ["ssh", ..]
        || ElsewherePrograms.Clusters.Contains(call.Name) && CloudCalls.Command(call) is ["exec", ..] && !call.Arguments.Any(a => a.Text == "--")
        || ElsewherePrograms.Unread.TryGetValue(call.Name, out var command)
        && call.Arguments is not [{ Text: "--version" or "--help" }]
        && (command is null || CloudCalls.Commands(call).Contains(command));

    private static string? Irreversible(GhCommand gh)
    {
        if (gh.Is("repo", "delete")) return "Ein GitHub-Repo wird gelöscht.";
        if (gh.Api is not { IsWrite: true } api) return null;
        var branchRef = api.Segments is ["repos", _, _, "git", "refs", "heads", var branch] && GitPush.IsProtected(branch);
        var repo = api.Method == "DELETE" && api.Segments is ["repos", _, _];
        return branchRef || repo || api.IsGraphql && api.Query.Contains("deleteRepository", StringComparison.OrdinalIgnoreCase)
            ? "Ein GitHub-Repo oder sein Hauptzweig wird gelöscht."
            : null;
    }
}
