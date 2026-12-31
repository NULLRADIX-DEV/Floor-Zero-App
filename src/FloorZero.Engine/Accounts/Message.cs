namespace FloorZero.Engine.Accounts;

internal sealed class Message(string text, IReadOnlyList<OutgoingMessage> originals)
{
    public string Text { get; } = text;

    // The messages of the CEO inside the text, without any intro
    public IReadOnlyList<OutgoingMessage> Originals { get; } = originals;

    public string? Id { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    // Arrived, not read yet
    public bool Queued { get; set; }

    public bool Accepted { get; set; }
}
