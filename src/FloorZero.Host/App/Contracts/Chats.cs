using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

public enum ChatKind { Topic, Person }

public enum ChatSender { Ceo, Person, System }

public enum ChatEntryKind { Text, Question, Approval, Plan, Preview }

// The id of a talk with a person is the id of the person
public sealed record ChatView(Guid Id, ChatKind Kind, long? Number, string Title, Guid PersonId, string LastText, DateTimeOffset LastAt,
    bool Unread, bool Writing, bool PlanPending, IReadOnlyList<Guid> ProjectIds) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record ChatEntry(string Id, Guid ChatId, DateTimeOffset At, ChatEntryKind Kind, ChatSender Sender, Guid? PersonId, string Text,
    bool Read, QuestionView? Question, ApprovalView? Approval, PlanView? Plan, PreviewView? Preview) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id;
}

public sealed record ChatPageRequest(Guid ChatId, string? Before);

public sealed record ChatPage(IReadOnlyList<ChatEntry> Entries, bool More);

// The same id again is the same message, no chat means a new topic
public sealed record SayRequest(Guid Id, Guid? ChatId, string Text, IReadOnlyList<Guid> ProjectIds, IReadOnlyList<Guid> FileIds, bool PlanFirst);

public sealed record SayAnswer(Guid ChatId, ChatEntry Entry);

public sealed record ReadChatRequest(Guid ChatId);
