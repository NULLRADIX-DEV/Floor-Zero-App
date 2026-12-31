using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

// Blocked: Message says what the CEO has to do
public enum HostPhase { Starting, NeedsSetup, NoDatabase, NeedsUpdate, Blocked, Ready }

public sealed record HostView(string Id, HostPhase Phase, string Message, DateTimeOffset Since, string Device, bool Motion, bool NeedsApply) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id;
}
