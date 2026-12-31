namespace FloorZero.Core.Guarding.Rules;

public sealed class PowerShellRule : IGuardRule
{
    public GuardDecision? Check(ToolRequest request, GuardScope scope)
    {
        var use = ToolInspector.Inspect(request).PowerShell;
        var programs = NameList.Set(scope.PublishPrograms);
        if (use?.UnreadWords.FirstOrDefault(programs.Contains) is { } name)
            return Decisions.Deny("unclear", $"Der Befehl ist für den Wächter nicht eindeutig lesbar: {PowerShellInspector.UnreadName(name)}.");

        return use switch
        {
            { EachTime.Count: > 0 } => Decisions.Ask("powershell", use.EachTime[0].EndsWith('.') ? use.EachTime[0] : $"{use.EachTime[0]}."),
            { Kinds.Count: > 0 } => Decisions.Ask("powershell", $"Danach immer erlaubt: {string.Join(", ", use.Kinds.Select(k => k.Name))}.") with { Kinds = use.Kinds },
            _ => null,
        };
    }
}
