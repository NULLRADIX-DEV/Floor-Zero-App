using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

public sealed record AlarmView(string Id, bool Open, DateTimeOffset? Since, IReadOnlyList<string> Unsaved) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id;
}
