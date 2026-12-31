using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

public enum WorkState { Waiting, Running, NeedsYou, InReview, Parked, Done, CheckedOff, Cancelled }

public sealed record OrderView(Guid Id, long Number, Guid ChatId, string Title, WorkState State, string? Reason, Guid PersonId, Guid? ProjectId,
    Guid? ParentId, bool IsTodo, bool Urgent, DateTimeOffset ChangedAt, string? Proof, decimal CostUsd, string Device) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record CheckOrderRequest(Guid OrderId);

public sealed record CancelOrderRequest(Guid OrderId);

public sealed record UrgentOrderRequest(Guid OrderId);
