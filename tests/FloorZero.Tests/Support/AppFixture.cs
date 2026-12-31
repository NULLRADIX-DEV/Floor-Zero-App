using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Tests.Support;

public sealed record AppReply(HttpStatusCode Status, string Body, IReadOnlyDictionary<string, string> Headers)
{
    public AppError Error => JsonSerializer.Deserialize<AppError>(Body, AppJson.Options)!;
}

public sealed class AppFixture : IAsyncDisposable
{
    public const string Page = "<!doctype html><title>Floor Zero</title>";
    public const string Outside = "lies beside the web folder";

    private static readonly HttpClient Client = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false });

    private readonly TempFolder _folder = new();
    private AppEndpoint? _endpoint;

    public AppFixture()
    {
        State = new AppState(Time);
        Write("web/index.html", Page);
        Write("web/assets/app-1a2b3c4d.js", "start();");
        Write("web/.hidden", Outside);
        Write("outside.txt", Outside);
    }

    public ManualTimeProvider Time { get; } = new();

    public AppState State { get; }

    public bool IsStarted => _endpoint is not null;

    public string Url => _endpoint!.Url;

    public int Port => new Uri(Url).Port;

    public IPAddress Address => IPAddress.Parse(new Uri(Url).Host);

    public async Task StartAsync(string webFolder = "web", int port = 0, IPAddress? address = null, IReadOnlyList<ILiveSource>? sources = null)
    {
        var options = new AppOptions(port, Path.Combine(_folder.Path, webFolder))
        {
            Calls = typeof(EchoCall).Assembly,
            Sources = sources,
            Address = address,
        };
        _endpoint = await AppEndpoint.StartAsync(options, State, Time, TestContext.Current.CancellationToken);
    }

    public async Task StopAsync()
    {
        if (_endpoint is not null) await _endpoint.DisposeAsync();
        _endpoint = null;
    }

    public string NewTicket()
    {
        var link = _endpoint!.NewLink();
        Assert.StartsWith($"{Url}/#", link);
        return link[(Url.Length + 2)..];
    }

    public async Task<string> EnterAsync()
    {
        var reply = await EnterAsync(NewTicket());
        Assert.Equal(HttpStatusCode.OK, reply.Status);
        using var answer = JsonDocument.Parse(reply.Body);
        return Assert.Single(answer.RootElement.EnumerateObject(), property => property.Name == "secret").Value.GetString()!;
    }

    public Task<AppReply> EnterAsync(string ticket) => SendAsync("POST", "/enter", body: JsonSerializer.Serialize(new { ticket }));

    public async Task<AppReply> CallAsync(string name, string body) => await SendAsync("POST", $"/api/{name}", $"Bearer {await EnterAsync()}", body);

    public async Task<AppReply> SendAsync(string method, string path, string? authorization = null, string? body = null,
        Action<HttpRequestMessage>? change = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), Url + path);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        if (authorization is not null) request.Headers.TryAddWithoutValidation("Authorization", authorization);
        change?.Invoke(request);
        using var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        return new AppReply(response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            response.Headers.Concat(response.Content.Headers).ToDictionary(header => header.Key, header => string.Join(", ", header.Value)));
    }

    // HttpClient tidies a path before it sends it
    public async Task<string> SendRawAsync(string path, IPAddress? to = null)
    {
        to ??= Address;
        using var client = new TcpClient(to.AddressFamily);
        await client.ConnectAsync(to, Port, TestContext.Current.CancellationToken);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: {Address}:{Port}\r\nConnection: close\r\n\r\n"),
            TestContext.Current.CancellationToken);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _folder.Dispose();
    }

    private void Write(string name, string text)
    {
        var file = Path.Combine(_folder.Path, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
