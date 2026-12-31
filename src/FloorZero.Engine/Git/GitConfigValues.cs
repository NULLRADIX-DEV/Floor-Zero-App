namespace FloorZero.Engine;

internal static class GitConfigValues
{
    public static async Task<IReadOnlyList<string>?> ReadAsync(GitCalls git, string folder, string pattern, string? file, CancellationToken ct) =>
        (await ReadPairsAsync(git, folder, pattern, file, ct))?.Select(pair => pair.Value).ToList();

    public static async Task<IReadOnlyList<(string Key, string Value)>?> ReadPairsAsync(GitCalls git, string folder, string pattern, string? file, CancellationToken ct)
    {
        string[] arguments = file is null
            ? ["config", "-z", "--get-regexp", pattern]
            : ["config", "-z", "--file", file, "--get-regexp", pattern];
        var result = await git.RunAsync(folder, arguments, ct);

        return result.ExitCode switch
        {
            0 => [.. result.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(Split)],
            1 => [],
            _ => null,
        };
    }

    private static (string Key, string Value) Split(string entry)
    {
        var separator = entry.IndexOf('\n');
        if (separator < 0)
        {
            return (entry, "");
        }

        return (entry[..separator], entry[(separator + 1)..].Trim());
    }
}
