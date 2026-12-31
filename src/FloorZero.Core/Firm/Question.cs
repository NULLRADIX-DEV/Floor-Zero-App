namespace FloorZero.Core.Firm;

public sealed record NewQuestion(Guid TopicId, Guid? OrderId, Guid? PersonId, string Text, IReadOnlyList<string> Options, bool Blocking);

public sealed record Question(Guid Id, long Number, Guid TopicId, Guid? OrderId, Guid? PersonId, string Text, IReadOnlyList<string> Options,
    bool Blocking, DateTimeOffset CreatedAt);
