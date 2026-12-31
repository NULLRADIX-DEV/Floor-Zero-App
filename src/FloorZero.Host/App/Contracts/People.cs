using System.Text.Json.Serialization;
using FloorZero.Core.Activity;

namespace FloorZero.Host.App.Contracts;

public sealed record PersonView(Guid Id, string Role, string Name, string Title, string Team, ActivityKind Activity, string Doing,
    DateTimeOffset Since, Guid? OrderId, long? OrderNumber) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}
