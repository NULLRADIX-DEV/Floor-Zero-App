using FloorZero.Engine;
using FloorZero.Engine.Accounts;
using FloorZero.Host;

namespace FloorZero.Tests.Support;

public static class SettingsSamples
{
    public static HostSettings Create(string name = "Ada Example") => new(
        new GitIdentity(name, "ada@example.org"),
        AllowedOwners: ["acme"],
        ProjectFolders: [Path.Combine(Path.GetTempPath(), "projects")],
        Released: ["example.org/acme/tool"],
        Blocked: ["blocked.example.org"],
        Account: new ClaudeAccount(Guid.CreateVersion7(), "main", Path.Combine(Path.GetTempPath(), "accounts", "main"), 2),
        DeviceId: Guid.CreateVersion7(),
        DeviceName: "desk",
        CompanyId: Guid.CreateVersion7())
    {
        BlockedServers = [],
        PublishServers = [],
        PublishPrograms = [],
    };
}
