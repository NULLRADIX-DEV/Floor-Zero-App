using System.Globalization;
using System.Text.Json.Serialization;
using FloorZero.Core.Activity;

namespace FloorZero.Host.App.Contracts;

public sealed record LogLine(long Id, DateTimeOffset At, Guid? PersonId, string Who, LogGroup Group, ActivityKind Activity, string Text,
    long? OrderNumber) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString(CultureInfo.InvariantCulture);
}

public sealed record LogPageRequest(long? Before, LogGroup? Group, Guid? PersonId, string? Team, bool Details);

public sealed record LogPage(IReadOnlyList<LogLine> Lines, bool More);

public sealed record LogEntryRequest(long Id);

public sealed record LogEntryView(LogLine Line, string Text, string? Detail);
