using System.Text.Json.Serialization;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Tests.Support;

public sealed record Note(string Id, string Text) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id;

    public static LiveChange Change(string name, string id, string text) => new(name, [new Note(id, text)], []);

    public static LiveChange Gone(string name, string id) => new(name, [], [id]);
}
