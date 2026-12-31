namespace FloorZero.Engine;

// Git with variables that count for these calls only
internal sealed class GitCalls(IReadOnlyDictionary<string, string>? variables)
{
    public Task<GitResult> RunAsync(string folder, IReadOnlyList<string> arguments, CancellationToken ct, bool contactsRemote = false) =>
        Git.RunAsync(folder, arguments, ct, contactsRemote, variables: variables);
}
