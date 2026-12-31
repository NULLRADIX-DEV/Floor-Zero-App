namespace FloorZero.Core.Guarding;

internal sealed class ShellFindings
{
    public List<ShellCall> Calls { get; } = [];

    public List<string> Unclear { get; } = [];

    public List<string> Texts { get; } = [];

    public List<string> Code { get; } = [];

    public List<PathValue> Values { get; } = [];

    public List<PathValue> Prefixed { get; } = [];

    public List<GitCommand> Git { get; } = [];

    public List<GhCommand> Gh { get; } = [];

    public List<DockerCommand> Docker { get; } = [];

    public bool ClaudeWeakened { get; set; }

    public bool Stale { get; set; }

    public bool TooManyCalls { get; set; }

    public void Note(string text, ShellWord value, IEnumerable<string?> folders)
    {
        Texts.Add(text);
        Indirect = true;
        Values.AddRange(folders.Select(folder => new PathValue(value, folder)));
    }

    public bool Indirect { get; set; }
}

internal sealed record PathValue(ShellWord Word, string? Folder);
