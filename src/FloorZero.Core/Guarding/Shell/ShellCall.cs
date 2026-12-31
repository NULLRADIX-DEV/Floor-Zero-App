namespace FloorZero.Core.Guarding;

public sealed record ShellCall(string Program, IReadOnlyList<ShellWord> Arguments)
{
    public string Name { get; } = ProgramName.Of(Program);

    public string? Folder { get; init; }

    public bool Remote { get; init; }

    public bool ExtraDynamic { get; init; }

    public string? Input { get; init; }

    public string? Piped { get; init; }

    public bool Below { get; init; }

    public bool FromFile { get; init; }

    public bool Stale { get; init; }

    public bool DropsSql { get; internal set; }

    public GitCommand? Git { get; internal set; }

    public GhCommand? Gh { get; internal set; }

    public DockerCommand? Docker { get; internal set; }

    public IReadOnlyList<ShellWord> Outputs { get; init; } = [];

    public IReadOnlyList<ShellWord> Inputs { get; init; } = [];
}
