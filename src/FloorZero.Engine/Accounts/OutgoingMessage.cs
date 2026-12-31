namespace FloorZero.Engine.Accounts;

// Accepted runs once, when Claude has read the message
public sealed record OutgoingMessage(string Text, Action? Accepted = null)
{
    public static implicit operator OutgoingMessage(string text) => new(text);
}
