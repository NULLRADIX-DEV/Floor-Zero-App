namespace FloorZero.Core.Firm;

public sealed record TemplatePerson(string Role, string Name, string Model);

public static class FirmTemplate
{
    public static IReadOnlyList<TemplatePerson> People { get; } =
    [
        new("cto", "Helena Voss", "opus"),
        new("dev-manager", "Ruben Thaler", "opus"),
        new("logic-reviewer", "Mira Stein", "opus"),
        new("allrounder", "Kai Nowak", "sonnet"),
        new("backend", "Jonas Weidt", "sonnet"),
        new("frontend", "Nadja Roth", "sonnet"),
        new("devops", "Timo Krug", "sonnet"),
        new("tester", "Paul Ebner", "sonnet"),
    ];
}
