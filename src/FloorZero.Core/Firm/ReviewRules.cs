namespace FloorZero.Core.Firm;

public static class ReviewRules
{
    public static Person? Choose(ReviewCheck check, IReadOnlyList<Person> people, IReadOnlySet<Guid> excluded, IReadOnlySet<Guid> busy)
    {
        var first = check == ReviewCheck.Runs ? "tester" : "logic-reviewer";
        var eligible = people
            .Where(p => p.Role is not ("cto" or "dev-manager") && !excluded.Contains(p.Id))
            .OrderByDescending(p => p.Role == first)
            .ToList();
        return eligible.Find(p => !busy.Contains(p.Id)) ?? eligible.FirstOrDefault();
    }
}
