using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace FloorZero.Tests.Support;

// Speaks to the hub the way a browser does: the secret in the address, JSON messages with an end mark
public sealed class HubSocket : IAsyncDisposable
{
    public const int Item = 2;
    public const int Completion = 3;

    private const int StreamInvocation = 4;
    private const int Ping = 6;
    private const char End = '\u001e';

    private readonly ClientWebSocket _socket = new();
    private readonly Queue<string> _received = [];
    private readonly StringBuilder _open = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public HttpStatusCode Status => _socket.HttpStatusCode;

    public async Task<bool> OpenAsync(string url, string? secret, string? origin)
    {
        _socket.Options.CollectHttpResponseDetails = true;
        if (origin is not null) _socket.Options.SetRequestHeader("Origin", origin);
        var address = $"{url.Replace("http://", "ws://")}/live{(secret is null ? "" : $"?access_token={secret}")}";
        try
        {
            await _socket.ConnectAsync(new Uri(address), Ct);
        }
        catch (WebSocketException)
        {
            return false;
        }

        await SendAsync(new { protocol = "json", version = 1 });
        Assert.Equal("{}", await ReceiveAsync());
        return true;
    }

    public Task FollowAsync(object? epoch, object? after) =>
        SendAsync(new { type = StreamInvocation, invocationId = "1", target = "Follow", arguments = new[] { epoch, after } });

    public async Task<JsonElement> NextAsync(int type)
    {
        while (true)
        {
            var message = JsonSerializer.Deserialize<JsonElement>(await ReceiveAsync());
            var found = message.GetProperty("type").GetInt32();
            if (found == Ping) continue;
            Assert.True(found == type, $"{message}");
            return message;
        }
    }

    public async Task<JsonElement> NextBatchAsync() => (await NextAsync(Item)).GetProperty("item");

    // True once the other side has closed
    public async Task<bool> IsClosedAsync()
    {
        try
        {
            while (await ReceiveAsync() is not "")
            {
            }
        }
        catch (WebSocketException)
        {
        }

        return _socket.State != WebSocketState.Open;
    }

    public ValueTask DisposeAsync()
    {
        _socket.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task SendAsync(object message) => _socket.SendAsync(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + End), WebSocketMessageType.Text, endOfMessage: true, Ct);

    private async Task<string> ReceiveAsync()
    {
        var buffer = new byte[16 * 1024];
        while (_received.Count == 0)
        {
            var result = await _socket.ReceiveAsync(buffer, Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct);
            if (result.MessageType == WebSocketMessageType.Close) return "";
            _open.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            var parts = _open.ToString().Split(End);
            foreach (var part in parts[..^1]) _received.Enqueue(part);
            _open.Clear().Append(parts[^1]);
        }

        return _received.Dequeue();
    }
}
