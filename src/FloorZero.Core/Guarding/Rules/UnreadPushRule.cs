namespace FloorZero.Core.Guarding.Rules;

// Commits leave through "git push"
public sealed class UnreadPushRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        if (actions.Gh.Any(gh => gh.Is("repo", "create") && gh.Args.Has("--push")))
            return Decisions.Deny("unread", "Lege das Repo ohne --push an und schiebe danach mit git push <remote> <zweig>.");
        return actions.Git.Any(git => git.Subcommand == "lfs" && git.Args.Positionals.FirstOrDefault()?.Text == "push")
               || actions.Calls.Any(call => call.Name == "git-lfs" && call.Arguments.FirstOrDefault()?.Text == "push")
            ? Decisions.Deny("unread", "LFS-Dateien werden noch nicht unterstützt, schiebe mit git push <remote> <zweig>.")
            : null;
    }
}
