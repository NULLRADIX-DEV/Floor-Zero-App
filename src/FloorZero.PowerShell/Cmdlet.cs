namespace FloorZero.PowerShell;

// Target is a path that the pipe never fills
internal enum Role { Word, Target, Value, Switch, Filter }

[Flags]
internal enum Trait
{
    None = 0,
    FromPipe = 1,
    TakesRest = 2,
    Lists = 4,
    PassesOn = 8,
    ReturnsPaths = 16,
    JoinsPaths = 32,
    RunsMembers = 64,
    PicksProperties = 128,
    MakesEntry = 256,
    Renames = 512,
    Reads = 1024,
    TellsFolder = 2048,
}

internal sealed record CmdletParameter(Role Role, string[] Names, int? Position, string? Option)
{
    public string Name => Names[0];

    public bool Is(string name) => Names.Contains(name, StringComparer.OrdinalIgnoreCase);
}

internal sealed record Cmdlet(string Name, string? Unix, IReadOnlyList<CmdletParameter> Parameters, Trait Traits)
{
    public bool Has(Trait trait) => Traits.HasFlag(trait);

    public CmdletParameter? Find(string name) => Parameters.Concat(CmdletTable.Common).FirstOrDefault(parameter => parameter.Is(name));
}
