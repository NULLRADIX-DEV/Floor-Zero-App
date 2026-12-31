namespace FloorZero.Core.Guarding;

// Names from the settings, blank entries count for nothing
internal static class NameList
{
    public static bool IsPartOf(IReadOnlyList<string> names, string text) =>
        Entries(names).Any(name => text.Contains(name, StringComparison.OrdinalIgnoreCase));

    public static HashSet<string> Set(IReadOnlyList<string> names) => new(Entries(names), StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Entries(IReadOnlyList<string> names) =>
        names.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim());
}
