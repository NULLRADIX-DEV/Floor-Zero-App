using System.Net;
using System.Text;
using FloorZero.Data;
using FloorZero.Engine.Accounts;
using FloorZero.Host;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Tests.Support;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace FloorZero.Tests.App;

public sealed class AppCallsTests : IAsyncDisposable
{
    private const string Text = """{ "text": "Bitte zuerst C:\\work\\shop eintragen." }""";
    private const string Inside = "C:\\work\\shop";

    private readonly AppFixture _app = new();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Call_answers_with_json()
    {
        var reply = await CallAsync("sample.echo", """{ "text": "Grüße" }""");

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.StartsWith("application/json", reply.Headers["Content-Type"]);
        Assert.Contains("\"text\":", reply.Body);
        Assert.Contains("Gr\\u00FC\\u00DFe", reply.Body);
    }

    [Fact]
    public async Task Call_gets_what_it_needs()
    {
        _app.State.Set(HostPhase.Ready, opened: new OpenedHost(SettingsSamples.Create(), new Database("Server=db.example.org")));

        var reply = await CallAsync("sample.device", "{}");

        Assert.Equal("""{"text":"desk"}""", reply.Body);
    }

    [Fact]
    public async Task Call_before_the_host_is_ready_is_refused() =>
        AssertError(await CallAsync("sample.device", "{}"), HttpStatusCode.BadRequest, AppErrorCode.Refused);

    [Fact]
    public async Task Refusal_shows_its_text()
    {
        var reply = await CallAsync("sample.refuse", Text);

        AssertError(reply, HttpStatusCode.BadRequest, AppErrorCode.Refused);
        Assert.Equal($"Bitte zuerst {Inside} eintragen.", reply.Error.Message);
    }

    [Fact]
    public async Task Database_error_shows_no_details() =>
        AssertNoDetails(await CallAsync("sample.database", Text), HttpStatusCode.ServiceUnavailable, AppErrorCode.Database);

    [Fact]
    public async Task Unexpected_error_shows_no_details() =>
        AssertNoDetails(await CallAsync("sample.break", Text), HttpStatusCode.InternalServerError, AppErrorCode.Failed);

    [Fact]
    public async Task Answer_that_cannot_be_written_shows_no_details() =>
        AssertNoDetails(await CallAsync("sample.unwritable", "{}"), HttpStatusCode.InternalServerError, AppErrorCode.Failed);

    [Fact]
    public async Task Missing_handler_is_501() =>
        AssertNoDetails(await CallAsync("sample.missing", Text), HttpStatusCode.NotImplemented, AppErrorCode.Missing);

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ broken")]
    [InlineData("{}")]
    [InlineData("""{ "text": null }""")]
    [InlineData("""{ "text": "a", "work": 1 }""")]
    public async Task Body_that_does_not_fit_is_400(string body) =>
        AssertNoDetails(await CallAsync("sample.echo", body), HttpStatusCode.BadRequest, AppErrorCode.Failed);

    [Fact]
    public async Task Body_above_one_megabyte_is_refused()
    {
        const int limit = 1024 * 1024;
        var frame = """{"text":""}""".Length;

        Assert.Equal(HttpStatusCode.OK, (await CallAsync("sample.echo", $$"""{"text":"{{new string('x', limit - frame)}}"}""")).Status);
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var reply = await _app.CallAsync("sample.echo", $$"""{"text":"{{new string('x', limit - frame + 1)}}"}""");

        AssertNoDetails(reply, HttpStatusCode.RequestEntityTooLarge, AppErrorCode.Failed);
    }

    [Theory]
    [InlineData("sample.echo", 1)]
    [InlineData("sample.refuse", 0)]
    [InlineData("sample.database", 0)]
    [InlineData("sample.missing", 0)]
    public async Task Only_a_successful_call_is_told(string name, int expected)
    {
        var told = 0;
        await using var services = new ServiceCollection()
            .AddSingleton(_app.State).AddSingleton<TimeProvider>(_app.Time)
            .AddSingleton<HostSettingsFile>().AddSingleton<ConnectionStringStore>().AddSingleton<ApiKeyStore>()
            .BuildServiceProvider();
        var calls = new AppCalls(typeof(EchoCall).Assembly, services, () => told++);
        var context = new DefaultHttpContext { Request = { Body = new MemoryStream(Encoding.UTF8.GetBytes(Text)) } };

        await Record.ExceptionAsync(() => calls.AnswerAsync(context, name));

        Assert.Equal(expected, told);
    }

    private async Task<AppReply> CallAsync(string name, string body)
    {
        await _app.StartAsync();
        return await _app.CallAsync(name, body);
    }

    private static void AssertError(AppReply reply, HttpStatusCode status, AppErrorCode code) =>
        Assert.Equal((status, code), (reply.Status, reply.Error.Code));

    private static void AssertNoDetails(AppReply reply, HttpStatusCode status, AppErrorCode code)
    {
        AssertError(reply, status, code);
        Assert.NotEmpty(reply.Error.Message);
        Assert.DoesNotContain("work", reply.Body);
        Assert.DoesNotContain("Exception", reply.Body);
        Assert.DoesNotContain("text", reply.Body, StringComparison.OrdinalIgnoreCase);
    }
}
