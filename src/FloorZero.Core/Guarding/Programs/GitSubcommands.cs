namespace FloorZero.Core.Guarding;

internal static class GitSubcommands
{
    public static readonly HashSet<string> Names = new(
        ("add am archive bisect blame branch bundle checkout cherry-pick clean clone commit config describe diff difftool fetch format-patch fsck gc " +
         "grep init log ls-files ls-remote ls-tree maintenance merge merge-base mergetool mv notes pull push range-diff rebase reflog remote repack " +
         "replace request-pull reset restore revert rev-list rev-parse rm shortlog show show-branch sparse-checkout stash status submodule switch tag " +
         "worktree apply cat-file count-objects diff-tree for-each-ref hash-object name-rev prune pack-refs update-ref update-index symbolic-ref " +
         "var verify-commit verify-tag whatchanged help version bugreport citool gui gitk lfs").Split(' '));

    public static readonly HashSet<string> Reading = new(
        "status log diff show blame ls-files ls-tree cat-file rev-parse rev-list merge-base describe shortlog".Split(' '));

    // The files their words name stay as they are
    public static readonly HashSet<string> LeavingFiles = [.. Reading, "grep", "show-ref", "reflog", "diff-tree", "fetch", "pull", "remote", "branch", "tag", "stash"];

    private static readonly Dictionary<string, HashSet<string>> KnownLong = new()
    {
        ["rebase"] = Set("--continue --abort --skip --quit --autostash --no-autostash --onto --root --interactive --keep-base --no-ff --force-rebase --fork-point --no-fork-point --verbose --quiet --stat --no-stat --rebase-merges --update-refs --no-update-refs --autosquash --no-autosquash --signoff --edit-todo --show-current-patch --reapply-cherry-picks --no-reapply-cherry-picks --empty --committer-date-is-author-date --reset-author-date"),
        ["difftool"] = Set("--no-prompt --prompt --tool --tool-help --gui --no-gui --dir-diff --no-symlinks --symlinks --trust-exit-code --no-trust-exit-code --cached --staged --name-only --name-status --stat"),
        ["bisect"] = Set("--term-new --term-old --no-checkout --first-parent --bisect-terms"),
        ["submodule"] = Set("--init --recursive --remote --force --quiet --cached --files --checkout --merge --rebase --name --reference --depth --no-fetch --jobs --branch --summary-limit --progress --dissociate"),
    };

    private sealed record Starter(string[] Long, char? Short = null, string ShortValues = "", bool NeedsValue = false);

    private static readonly Dictionary<string, Starter> Starters = new()
    {
        ["fetch"] = new(["--upload-pack"]),
        ["pull"] = new(["--upload-pack"]),
        ["ls-remote"] = new(["--upload-pack", "--exec"]),
        ["clone"] = new(["--upload-pack"], 'u', "bocj"),
        ["push"] = new(["--receive-pack", "--exec"]),
        ["archive"] = new(["--exec"]),
        ["grep"] = new(["--open-files-in-pager"], 'O', "efABCm", NeedsValue: true),
    };

    public static string? Unreadable(string subcommand, IReadOnlyList<ShellWord> words)
    {
        if (subcommand == "filter-branch") return "startet Befehle und ist nicht lesbar, schreibe die Schritte einzeln";
        if (words.TakeWhile(w => w.Text != "--").Any(w => StartsProgram(subcommand, w.Text))) return "startet ein Programm, lass --upload-pack, --receive-pack, --exec und -O weg";
        if (!KnownLong.TryGetValue(subcommand, out var known)) return null;
        foreach (var word in words)
        {
            var text = word.Text;
            if (word.Dynamic || word.Glob) return "braucht ausgeschriebene Namen ohne Variablen und Platzhalter";
            if (text is "run" && subcommand == "bisect" || text is "foreach" && subcommand == "submodule") return "startet Befehle und ist nicht lesbar, schreibe die Schritte einzeln";
            if (text.StartsWith("--", StringComparison.Ordinal) && !known.Contains(text.Split('=', 2)[0])) return $"die Option {text} ist nicht vollständig ausgeschrieben oder nicht bekannt";
            if (text.Length > 1 && text[0] == '-' && text[1] != '-' && text.Contains('x') && subcommand is "rebase" or "difftool") return "startet Befehle und ist nicht lesbar, schreibe die Schritte einzeln";
        }

        return null;
    }

    private static bool StartsProgram(string subcommand, string text)
    {
        if (!Starters.TryGetValue(subcommand, out var starter)) return false;
        var name = text.Split('=', 2)[0];
        if (name.StartsWith("--", StringComparison.Ordinal)) return name.Length > 2 && starter.Long.Any(l => l.StartsWith(name, StringComparison.Ordinal)) && (!starter.NeedsValue || text.Contains('='));
        if (starter.Short is not { } letter || text.Length < 2 || text[0] != '-') return false;
        var at = text.IndexOf(letter);
        return at > 0 && !text[1..at].Any(starter.ShortValues.Contains) && (!starter.NeedsValue || at < text.Length - 1);
    }

    private static HashSet<string> Set(string text) => [.. text.Split(' ')];
}
