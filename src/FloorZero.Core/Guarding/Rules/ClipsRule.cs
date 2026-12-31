namespace FloorZero.Core.Guarding.Rules;

public sealed class ClipsRule : IGuardRule
{
    internal const string OwnProgram = "clips";

    private static readonly string[] Publishing = ["upload", "publish"];
    private static readonly HashSet<string> Runners = ["pwsh", "powershell", "bash", "sh", "dotnet", "npx", "tsx", "uv"];

    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        var programs = NameList.Set(scope.PublishPrograms);
        programs.Add(OwnProgram);
        var blocked = (actions.Mcp is { } mcp
                       && NameList.IsPartOf(scope.PublishServers, mcp.Full)
                       && Publishing.Any(p => mcp.Full.Contains(p, StringComparison.OrdinalIgnoreCase)))
                      || actions.Calls.Any(call => IsPublish(call, programs));
        return blocked ? Decisions.Deny("clips", "Clips werden erst mit der Freigabe pro Clip hochgeladen oder veröffentlicht.") : null;
    }

    private static bool IsPublish(ShellCall call, HashSet<string> programs) =>
        call.Arguments.Any(a => Publishing.Contains(a.Text.ToLowerInvariant()))
        && (programs.Contains(call.Name)
            || (Interpreters.IsInterpreter(call.Name) || Runners.Contains(call.Name))
            && call.Arguments.Any(a => programs.Contains(Path.GetFileNameWithoutExtension(a.Text))));
}
