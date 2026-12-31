using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

// Closed: the order ended before an answer came
public enum QuestionState { Open, Answered, Closed }

public sealed record QuestionView(Guid Id, long Number, Guid ChatId, Guid? OrderId, Guid? PersonId, string Text, IReadOnlyList<string> Options,
    bool Blocking, QuestionState State, string? Answer, DateTimeOffset AskedAt) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record AnswerQuestionRequest(Guid QuestionId, string Answer);
