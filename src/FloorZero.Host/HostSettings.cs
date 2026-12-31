using FloorZero.Engine;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host;

public sealed record HostSettings(
    GitIdentity Committer,
    IReadOnlyList<string> AllowedOwners,
    IReadOnlyList<string> ProjectFolders,
    IReadOnlyList<string> Released,
    IReadOnlyList<string> Blocked,
    ClaudeAccount Account,
    Guid DeviceId,
    string DeviceName,
    Guid CompanyId)
{
    // Null means never confirmed in setup
    public IReadOnlyList<string>? BlockedServers { get; init; }

    public IReadOnlyList<string>? PublishServers { get; init; }

    public IReadOnlyList<string>? PublishPrograms { get; init; }
}
