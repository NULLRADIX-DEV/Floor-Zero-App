namespace FloorZero.Core.Guarding;

internal sealed class OptionSet
{
    private OptionSet(HashSet<string> values, HashSet<string>? known)
    {
        Values = values;
        Known = known;
    }

    public HashSet<string> Values { get; }

    public HashSet<string> Pairs { get; private init; } = [];

    public HashSet<string>? Known { get; }

    public static OptionSet Loose(string values) => new(Split(values), null);

    public OptionSet WithPairs(string pairs) => new([.. Values, .. Split(pairs)], Known) { Pairs = Split(pairs) };

    public static OptionSet Strict(string values, string flags) =>
        new(Split(values), [.. Split(values), .. Split(flags)]);

    private static HashSet<string> Split(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
}
