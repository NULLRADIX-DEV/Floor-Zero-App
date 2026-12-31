using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using FloorZero.Host;
using FloorZero.Host.App.Radio;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App;

public sealed class AppEndpointTests : IAsyncDisposable
{
    private readonly AppFixture _app = new();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Listens_on_loopback_only()
    {
        await _app.StartAsync();

        Assert.Equal(127, _app.Address.GetAddressBytes()[0]);
        Assert.Contains("200 OK", await _app.SendRawAsync("/"));
        var others = NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(card => card.GetIPProperties().UnicastAddresses).Select(own => own.Address)
            .Concat([IPAddress.Loopback, IPAddress.IPv6Loopback, IPAddress.Parse("127.0.0.2")])
            .Distinct().ToList();
        Assert.DoesNotContain(_app.Address, others);
        Assert.All(await Task.WhenAll(others.Select(AnswersAsync)), Assert.False);
    }

    [Fact]
    public async Task Every_run_has_its_own_address()
    {
        await using var second = new AppFixture();

        await _app.StartAsync();
        await second.StartAsync();

        Assert.NotEqual(IPAddress.Loopback, _app.Address);
        Assert.NotEqual(_app.Address, second.Address);
    }

    [Fact]
    public async Task Nobody_else_can_take_the_port()
    {
        await _app.StartAsync();
        using var other = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        other.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

        Assert.Throws<SocketException>(() =>
        {
            other.Bind(new IPEndPoint(_app.Address, _app.Port));
            other.Listen();
        });
    }

    [Fact]
    public async Task Taken_port_is_named()
    {
        await _app.StartAsync();
        await using var second = new AppFixture();

        var failure = await Assert.ThrowsAsync<HostException>(() => second.StartAsync(port: _app.Port, address: _app.Address));

        Assert.Contains($"Port {_app.Port}", failure.Message);
    }

    [Fact]
    public async Task Address_this_pc_does_not_have_stops_the_start()
    {
        var foreign = IPAddress.Parse("192.0.2.1");

        var failure = await Assert.ThrowsAsync<HostException>(() => _app.StartAsync(address: foreign));

        Assert.Contains("192.0.2.1", failure.Message);
        Assert.Contains("nicht gestartet", failure.Message);
    }

    [Theory]
    [InlineData("localhost:{port}")]
    [InlineData("example.org")]
    [InlineData("example.org:{port}")]
    [InlineData("127.0.0.1:{port}")]
    [InlineData("{address}")]
    [InlineData("{address}:1")]
    public async Task Other_host_header_is_refused(string host)
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();

        foreach (var (method, path) in new[] { ("GET", "/"), ("POST", "/enter"), ("POST", "/api/sample.echo"), ("GET", "/live") })
        {
            var reply = await _app.SendAsync(method, path, $"Bearer {secret}",
                change: request => request.Headers.Host = Fill(host));

            Assert.Equal((HttpStatusCode.BadRequest, ""), (reply.Status, reply.Body));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer ")]
    [InlineData("Bearer 00")]
    [InlineData("Basic {secret}")]
    [InlineData("{secret}")]
    [InlineData("Bearer {secret}x")]
    [InlineData("Bearer {ticket}")]
    public async Task Call_without_the_secret_is_401(string? header)
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();
        var authorization = header?.Replace("{secret}", secret).Replace("{ticket}", _app.NewTicket());

        foreach (var (method, path) in new[]
        {
            ("POST", "/api/sample.echo"), ("POST", "/API/sample.echo"), ("POST", "/api/sample.missing"), ("GET", "/api/sample.echo"),
            ("POST", "/api"), ("PUT", "/files/new"), ("GET", "/live"),
        })
        {
            var reply = await _app.SendAsync(method, path, authorization, """{ "text": "hello" }""");

            Assert.Equal((HttpStatusCode.Unauthorized, ""), (reply.Status, reply.Body));
        }
    }

    [Fact]
    public async Task Secret_is_checked_before_the_name_of_a_call()
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();
        await using var earlier = new AppFixture();
        await earlier.StartAsync();
        var old = await earlier.EnterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.SendAsync("POST", "/api/alive", body: "{}")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.SendAsync("POST", "/api/alive", $"Bearer {old}", "{}")).Status);
        Assert.Equal(HttpStatusCode.NotImplemented, (await _app.SendAsync("POST", "/api/alive", $"Bearer {secret}", "{}")).Status);
    }

    [Fact]
    public async Task Secret_in_the_address_opens_no_call()
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();

        foreach (var (method, path) in new[] { ("POST", "/api/sample.echo"), ("PUT", "/files/new") })
        {
            var reply = await _app.SendAsync(method, $"{path}?access_token={secret}", body: """{ "text": "hello" }""",
                change: request => request.Headers.Add("Origin", _app.Url));

            Assert.Equal(HttpStatusCode.Unauthorized, reply.Status);
        }
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/?theme=dark")]
    public async Task Page_itself_needs_no_secret(string path)
    {
        await _app.StartAsync();

        var reply = await _app.SendAsync("GET", path);

        Assert.Equal((HttpStatusCode.OK, AppFixture.Page), (reply.Status, reply.Body));
        Assert.StartsWith("text/html", reply.Headers["Content-Type"]);
    }

    [Fact]
    public async Task Ticket_works_once()
    {
        await _app.StartAsync();
        var ticket = _app.NewTicket();

        Assert.Equal(HttpStatusCode.OK, (await _app.EnterAsync(ticket)).Status);
        var again = await _app.EnterAsync(ticket);

        Assert.Equal((HttpStatusCode.Unauthorized, ""), (again.Status, again.Body));
    }

    [Fact]
    public async Task Ticket_ends_after_a_minute()
    {
        await _app.StartAsync();
        var ticket = _app.NewTicket();

        _app.Time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.EnterAsync(ticket)).Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "ticket": null }""")]
    public async Task Enter_without_a_ticket_is_400(string body)
    {
        await _app.StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await _app.SendAsync("POST", "/enter", body: body)).Status);
    }

    [Fact]
    public async Task Secret_is_never_in_a_link()
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();
        var ticket = _app.NewTicket();

        Assert.Matches("^[0-9a-f]{64}$", ticket);
        Assert.NotEqual(secret, ticket);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.SendAsync("POST", "/api/sample.echo", $"Bearer {ticket}")).Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("http://example.org")]
    [InlineData("http://{address}:1")]
    [InlineData("http://127.0.0.1:{port}")]
    [InlineData("http://localhost:{port}")]
    [InlineData("https://{address}:{port}")]
    [InlineData("http://{address}:{port}.example.org")]
    public async Task Foreign_origin_cannot_open_the_socket(string? origin)
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await OpenAsync(secret, origin is null ? null : Fill(origin)));
        Assert.Equal(HttpStatusCode.Unauthorized, await OpenAsync(_app.NewTicket(), _app.Url));
        Assert.NotEqual(HttpStatusCode.Unauthorized, await OpenAsync(secret, _app.Url));
    }

    [Fact]
    public async Task Headers_forbid_foreign_scripts()
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();

        foreach (var (method, path, status) in new[]
        {
            ("GET", "/", HttpStatusCode.OK), ("GET", "/none", HttpStatusCode.NotFound), ("GET", "/assets/none.js", HttpStatusCode.NotFound),
            ("POST", "/enter", HttpStatusCode.BadRequest), ("POST", "/api/sample.missing", HttpStatusCode.NotImplemented),
            ("PUT", "/files/new", HttpStatusCode.NotFound),
        })
        {
            var reply = await _app.SendAsync(method, path, $"Bearer {secret}");

            Assert.Equal(status, reply.Status);
            AssertHeaders(reply);
        }
    }

    [Fact]
    public async Task Refused_host_gets_the_headers_too()
    {
        await _app.StartAsync();

        var reply = await _app.SendAsync("GET", "/", change: request => request.Headers.Host = "example.org");

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        AssertHeaders(reply);
    }

    [Fact]
    public async Task Only_files_below_assets_stay_in_the_browser()
    {
        await _app.StartAsync();

        var reply = await _app.SendAsync("GET", "/assets/app-1a2b3c4d.js");

        Assert.Equal((HttpStatusCode.OK, "start();"), (reply.Status, reply.Body));
        Assert.Equal(["immutable", "max-age=31536000", "public"], reply.Headers["Cache-Control"].Split(", ").Order());
        Assert.Contains("default-src 'none'", reply.Headers["Content-Security-Policy"]);
    }

    [Theory]
    [InlineData("/../outside.txt")]
    [InlineData("/%2e%2e/outside.txt")]
    [InlineData("/..%2foutside.txt")]
    [InlineData("/..%5coutside.txt")]
    [InlineData("/assets/../../outside.txt")]
    [InlineData("/assets/..%5c..%5coutside.txt")]
    [InlineData("//outside.txt")]
    [InlineData("/.hidden")]
    [InlineData("/assets/")]
    [InlineData("/none")]
    public async Task Path_outside_the_web_folder_is_404(string path)
    {
        await _app.StartAsync();

        var answer = await _app.SendRawAsync(path);

        Assert.StartsWith("HTTP/1.1 404 ", answer);
        Assert.DoesNotContain(AppFixture.Outside, answer);
    }

    [Fact]
    public async Task Missing_page_says_how_to_build_it()
    {
        await _app.StartAsync("none");

        var reply = await _app.SendAsync("GET", "/");

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Equal("text/plain; charset=utf-8", reply.Headers["Content-Type"]);
        Assert.Contains("npm ci", reply.Body);
        Assert.Contains("npm run build", reply.Body);
        Assert.Contains("web", reply.Body);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync("GET", "/index.html")).Status);
    }

    private string Fill(string text) => text.Replace("{address}", $"{_app.Address}").Replace("{port}", $"{_app.Port}");

    private void AssertHeaders(AppReply reply)
    {
        Assert.Equal(
            "default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self'; "
            + $"media-src 'self' {string.Join(' ', RadioHosts.Origins)}; "
            + $"connect-src 'self' ws://{_app.Address}:{_app.Port}; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
            reply.Headers["Content-Security-Policy"]);
        Assert.Equal("nosniff", reply.Headers["X-Content-Type-Options"]);
        Assert.Equal("no-referrer", reply.Headers["Referrer-Policy"]);
        Assert.Equal("no-store", reply.Headers["Cache-Control"]);
    }

    private async Task<bool> AnswersAsync(IPAddress address)
    {
        try
        {
            return (await _app.SendRawAsync("/", address)).Contains(AppFixture.Page);
        }
        catch (Exception exception) when (exception is SocketException or IOException)
        {
            return false;
        }
    }

    private async Task<HttpStatusCode> OpenAsync(string key, string? origin) =>
        (await _app.SendAsync("GET", $"/live?access_token={key}", change: request =>
        {
            if (origin is not null) request.Headers.TryAddWithoutValidation("Origin", origin);
        })).Status;
}
