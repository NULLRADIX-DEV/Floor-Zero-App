namespace FloorZero.Core.Firm;

public sealed record NewOrder(Guid TopicId, Guid? ParentId, OrderKind Kind, OrderPlace Place, Guid? ProjectId, string? Folder,
    Guid DeviceId, Guid PersonId, Guid DelegatedBy, string Title, string CeoText, string Brief)
{
    public IReadOnlyList<string> Writable { get; init; } = [];

    public ReviewCheck? Check { get; init; }

    public string? Commit { get; init; }
}
