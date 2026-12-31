using System.Net;
using System.Text;
using System.Text.Json;

namespace FloorZero.Tests.Support;

public sealed record GuardReply(HttpStatusCode Status, string Body)
{
    public string Decision => Read("decision");

    public string Reason => Read("reason");

    public string Stage => Read("event");

    private string Read(string name)
    {
        Assert.Equal(HttpStatusCode.OK, Status);
        using var document = JsonDocument.Parse(Body);
        return document.RootElement.GetProperty(name).GetString()!;
    }
}

public static class GuardClient
{
    private static readonly HttpClient Client = new();

    public static string Call(string tool, object input, string folder, string stage = GuardProgram.Permission, string? toolUseId = null) =>
        JsonSerializer.Serialize(new { session_id = "claude-1", hook_event_name = stage, tool_use_id = toolUseId, tool_name = tool, tool_input = input, cwd = folder });

    public static async Task<GuardReply> PostAsync(string url, string? authorization, string body, Action<HttpRequestMessage>? change = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/guard") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (authorization is not null) request.Headers.TryAddWithoutValidation("Authorization", authorization);
        change?.Invoke(request);
        using var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        return new GuardReply(response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
