using System.Collections.Concurrent;
using System.Net;
using System.Text;
using FloorZero.Host;
using FloorZero.Host.App;
using FloorZero.Host.Commands;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App;

[Collection(typeof(EnvironmentCollection))]
public sealed class AppCommandTests : IDisposable
{
    private readonly FloorZeroHome _home = new();
    private readonly ConcurrentQueue<string> _opened = [];
    private readonly ConcurrentQueue<string> _printed = [];
    private readonly BlockingCollection<string?> _typed = [];

    public void Dispose()
    {
        _typed.Dispose();
        _home.Dispose();
    }

    [Fact]
    public async Task Window_opens_and_o_opens_another()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var running = RunAsync([], stop.Token);
        await Wait.UntilAsync(() => _opened.Count == 1);

        _typed.Add("x", stop.Token);
        _typed.Add("o", stop.Token);
        await Wait.UntilAsync(() => _opened.Count == 2);

        await stop.CancelAsync();
        Assert.Equal(0, await running);
        Assert.Equal(2, _opened.Distinct().Count());
        Assert.Single(_opened.Select(link => new Uri(link).Authority).Distinct());
        Assert.All(_opened, link => Assert.Matches("^http://127(\\.[0-9]{1,3}){3}:[0-9]+/#[0-9a-f]{64}$", link));
        Assert.All(_printed, line => Assert.DoesNotContain("#", line));
    }

    [Fact]
    public async Task Link_goes_to_the_output_without_a_browser_and_works()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var running = RunAsync(["--no-browser", "--port", "0"], stop.Token);
        await Wait.UntilAsync(() => !_printed.IsEmpty);
        var link = new Uri(Assert.Single(_printed));

        using var client = new HttpClient();
        using var entered = await client.PostAsync(new Uri(link, "/enter"), new StringContent($$"""{ "ticket": "{{link.Fragment[1..]}}" }"""), stop.Token);

        Assert.Equal(HttpStatusCode.OK, entered.StatusCode);
        Assert.Empty(_opened);
        await stop.CancelAsync();
        Assert.Equal(0, await running);
    }

    [Fact]
    public async Task Closed_input_does_not_end_the_app()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _typed.Add(null, stop.Token);

        var running = RunAsync([], stop.Token);
        await Wait.UntilAsync(() => _typed.Count == 0 && !_opened.IsEmpty);

        Assert.NotSame(running, await Task.WhenAny(running, Task.Delay(100, stop.Token)));
        await stop.CancelAsync();
        Assert.Equal(0, await running);
    }

    [Theory]
    [InlineData("--port")]
    [InlineData("--port", "x")]
    [InlineData("--port", "-1")]
    [InlineData("--port", "65536")]
    [InlineData("--other")]
    [InlineData("extra")]
    public async Task Wrong_arguments_show_the_usage(params string[] arguments)
    {
        Assert.Equal(1, await RunAsync(arguments, TestContext.Current.CancellationToken));
        Assert.Contains("floorzero app [--port <n>] [--no-browser]", Assert.Single(_printed));
        Assert.Empty(_opened);
    }

    private Task<int> RunAsync(string[] arguments, CancellationToken ct) => new AppCommand(
        new HostStartup(new MemoryConnectionStringStore(), new FakeSetupDatabase()), new TypedInput(_typed), new PrintedLines(_printed),
        _opened.Enqueue, new AppOptions(WebFolder: _home.Path)).RunAsync(arguments, ct);

    private sealed class PrintedLines(ConcurrentQueue<string> lines) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void WriteLine(string? value) => lines.Enqueue(value ?? "");
    }

    // Blocks like a console
    private sealed class TypedInput(BlockingCollection<string?> lines) : TextReader
    {
        public override string? ReadLine() => lines.Take();
    }
}
