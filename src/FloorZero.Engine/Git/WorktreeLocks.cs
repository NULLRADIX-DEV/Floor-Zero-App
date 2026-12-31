namespace FloorZero.Engine;

internal static class WorktreeLocks
{
    private static readonly string[] Files = ["index.lock", "HEAD.lock"];

    // A killed git leaves them behind. Only for a tree whose session has ended
    public static async Task ClearAsync(GitCalls git, string tree, CancellationToken ct)
    {
        foreach (var file in Files)
        {
            var path = (await git.RunAsync(tree, ["rev-parse", "--git-path", file], ct)).EnsureSuccess().Output.Trim();
            var left = Path.GetFullPath(path, tree);
            await PatientDelete.RunAsync(() => File.Delete(left), 10, TimeSpan.FromMilliseconds(200), ct);
        }
    }
}
