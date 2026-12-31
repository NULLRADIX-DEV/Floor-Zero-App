namespace FloorZero.PowerShell;

internal sealed class ReadingNotes
{
    public const string SetsVariable = "Eigenschaften und besondere Variablen werden gesetzt";

    public List<string> Kinds { get; } = [];

    public List<string> EachTime { get; } = [];

    public List<string> Unclear { get; } = [];

    public List<string> NoKind { get; } = [];
}
