namespace FloorZero.Core.Guarding;

public sealed record ParsedOption(string Name, ShellWord? Value, ShellWord? Extra = null);

public sealed class ParsedArgs
{
    public List<ParsedOption> Options { get; } = [];

    public List<ShellWord> Positionals { get; } = [];

    public List<string> Unknown { get; } = [];

    public List<ShellWord> Rest { get; } = [];

    public bool Has(params string[] names) => Options.Any(o => names.Contains(o.Name));

    public ShellWord? ValueOf(params string[] names) => Options.FirstOrDefault(o => names.Contains(o.Name) && o.Value is not null)?.Value;

    public void RejectRepeated(string program, params string[] additive)
    {
        var repeated = Options.Where(o => o.Value is not null && !additive.Contains(o.Name)).GroupBy(o => o.Name).FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null) throw new UnclearException($"Die Option {repeated.Key} steht mehrfach bei {program}, schreibe sie nur einmal");
    }

    public IEnumerable<ShellWord> ValuesOf(params string[] names) =>
        Options.Where(o => names.Contains(o.Name) && o.Value is not null).Select(o => o.Value!);
}
