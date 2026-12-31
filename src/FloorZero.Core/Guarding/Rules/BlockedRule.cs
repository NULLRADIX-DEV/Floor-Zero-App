namespace FloorZero.Core.Guarding.Rules;

public sealed class BlockedRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var actions = ToolInspector.Inspect(request);
        if (actions.Mcp is { } target && NameList.IsPartOf(scope.BlockedServers, target.Server))
            return Decisions.Deny("blocked", "Dieser Server ist gesperrt.");

        var blocked = BlockList.Read(scope.BlockedHosts);
        if (blocked.Unreadable is { } entry)
            return Decisions.Deny("blocked", $"Der Sperrlisten-Eintrag \"{entry}\" ist nicht lesbar.");

        var folders = scope.BlockedFolders.Where(folder => !string.IsNullOrWhiteSpace(folder)).ToList();
        if (actions.Paths.Any(p => folders.Any(f => p.Reaches(f, actions.Links))) || SafetyNet.HitsFolder(actions.Texts, folders))
            return Decisions.Deny("blocked", "Dieser Ordner ist gesperrt.");

        var named = actions.Hosts.Any(host => blocked.Hosts.Any(other => HostName.Matches(host, other)))
                    || SafetyNet.HitsHost(actions.Texts, blocked.Hosts)
                    || AddressPaths.Named(actions, blocked.Paths)
                    || McpToolName.TryParse(request.Tool, out _) && RepoFields.Named(request.Input, blocked.Paths);
        return named ? Decisions.Deny("blocked", "Diese Adresse ist gesperrt.") : null;
    }
}
