using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

// Lapsed: the session ended before a decision
public enum ApprovalState { Open, Granted, Refused, Used, Lapsed }

public sealed record LastingKindView(string Name, bool OneFile, bool Changed);

// Lasting is empty when the grant counts once
public sealed record ApprovalView(Guid Id, Guid? ChatId, Guid? OrderId, Guid? PersonId, string Reason, string Folder, string Call,
    IReadOnlyList<LastingKindView> Lasting, ApprovalState State, DateTimeOffset AskedAt, DateTimeOffset? DecidedAt) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record DecideApprovalRequest(Guid ApprovalId, bool Granted);

public sealed record StandingView(Guid Id, string Name, DateTimeOffset Since);

public sealed record StandingList(IReadOnlyList<StandingView> Items);

public sealed record RevokeApprovalRequest(Guid Id);
