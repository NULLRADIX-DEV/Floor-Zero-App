using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Support;

public static class ClaudeSessionMessages
{
    public static async Task<string> SendAsync(this ClaudeSession session, string text, CancellationToken ct)
    {
        var messageId = Guid.NewGuid().ToString();
        await session.SendAsync(messageId, text, ct);
        return messageId;
    }
}
