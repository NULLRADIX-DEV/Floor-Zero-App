using FloorZero.Core;
using FloorZero.Core.Guarding;
using FloorZero.Core.Repos;

namespace FloorZero.Host.Sessions;

public static class GuardScopes
{
    public static GuardScope For(string worktree, string guardProgram, HostSettings settings)
    {
        var folders = new List<string>();
        var addresses = new List<string>();
        foreach (var entry in settings.Blocked)
        {
            // The guard reads addresses itself, also ones it cannot read
            if (RepoEntry.Parse(entry, block: true)?.Folder is { } folder)
            {
                folders.Add(folder);
            }
            else
            {
                addresses.Add(entry);
            }
        }

        // The guard excepts the work folder itself
        List<string> protectedPaths =
        [
            FloorZeroPaths.Home,
            Path.GetDirectoryName(guardProgram)!,
            settings.Account.ConfigDirectory,
            Path.Combine(worktree, ".claude"),
        ];
        // The start has checked that setup confirmed all three
        return new GuardScope(worktree, [], folders, addresses, protectedPaths, PlanPending: false, ReviewedCommit: null)
        {
            BlockedServers = settings.BlockedServers!,
            PublishServers = settings.PublishServers!,
            PublishPrograms = settings.PublishPrograms!,
        };
    }
}
