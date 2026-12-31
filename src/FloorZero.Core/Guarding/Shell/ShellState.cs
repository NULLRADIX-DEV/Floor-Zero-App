namespace FloorZero.Core.Guarding;

internal sealed class ShellState
{
    public const int MaxFolders = 4;

    public List<string?> Folders { get; set; } = [];

    public List<string?>? ChainBefore { get; set; }

    public List<string?>? Fresh { get; set; }

    public bool Remote { get; init; }

    public int Loops { get; set; }

    public List<ShellCall> LoopBody { get; } = [];

    public List<ShellWord> LoopValues { get; } = [];

    public bool LoopGroups { get; set; }

    public void EndLoop()
    {
        LoopBody.Clear();
        LoopValues.Clear();
        LoopGroups = false;
    }

    public string? Piped { get; set; }

    // Pipe input of the group, loop or if block we are in
    public string? BlockInput { get; set; }

    public int OpenBlocks { get; set; }

    public int BlockInputDepth { get; set; } = -1;

    public ShellState Copy() => new() { Folders = [.. Folders], ChainBefore = ChainBefore is null ? null : [.. ChainBefore], Fresh = Fresh is null ? null : [.. Fresh], Remote = Remote, Piped = Piped, BlockInput = Piped ?? BlockInput };
}
