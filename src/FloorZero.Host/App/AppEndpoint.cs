using System.Net;
using System.Net.Sockets;
using FloorZero.Engine.Accounts;
using FloorZero.Host.App.Live;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.Extensions.FileProviders;

namespace FloorZero.Host.App;

public sealed class AppEndpoint : IAsyncDisposable
{
    private const long MaxBody = 1024 * 1024;
    private const string Scheme = "Bearer ";
    private const string NotBuilt =
        "Die Oberfläche fehlt noch: im Ordner web erst npm ci und dann npm run build ausführen, danach Floor Zero neu bauen.";

    private static readonly PathString SocketPath = "/live";
    private static readonly PathString[] Guarded = ["/api", "/files", SocketPath];

    private readonly WebApplication _app;
    private readonly AppKeys _keys;
    private readonly PageHeaders _headers = new([]);
    private string _authority = string.Empty;

    private AppEndpoint(AppOptions options, IPAddress address, AppState state, TimeProvider time)
    {
        _keys = new AppKeys(time);

        // No configuration adds an address and nothing logs, the address of the socket holds the secret
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(address, options.Port);
            kestrel.Limits.MaxRequestBodySize = MaxBody;
        });
        builder.Services.AddRoutingCore();
        builder.Services.AddSignalR(hub => hub.EnableDetailedErrors = false)
            .AddJsonProtocol(json => json.PayloadSerializerOptions = AppJson.Options);
        builder.Services.AddSingleton(state).AddSingleton(time)
            .AddSingleton(new HostSettingsFile()).AddSingleton(new ConnectionStringStore()).AddSingleton(new ApiKeyStore())
            .AddSingleton(services => new LivePump(
                new LiveLog(),
                state,
                () => options.Sources ?? AppParts.Create<ILiveSource>(typeof(AppEndpoint).Assembly, services),
                time,
                Console.Error.WriteLine));
        _app = builder.Build();

        _app.Use(SetHeadersAsync);
        _app.Use(CheckHostAsync);
        _app.Use(AppErrors.CatchAsync);
        _app.Use(EnterAsync);
        ServePage(options.WebFolder ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"));
        _app.Use(CheckSecretAsync);
        _app.UseRouting();
        var pump = _app.Services.GetRequiredService<LivePump>();
        var calls = new AppCalls(options.Calls, _app.Services, pump.Wake);
        _app.MapPost("/api/{name}", (RequestDelegate)(context => calls.AnswerAsync(context, (string)context.Request.RouteValues["name"]!)));
        _app.MapHub<LiveHub>(SocketPath, connection => connection.Transports = HttpTransportType.WebSockets);
    }

    public string Url => $"http://{_authority}";

    public string NewLink() => $"{Url}/#{_keys.NewTicket()}";

    public static async Task<AppEndpoint> StartAsync(AppOptions options, AppState state, TimeProvider time, CancellationToken ct)
    {
        var address = options.Address ?? LoopbackAddress.New();
        var endpoint = new AppEndpoint(options, address, state, time);
        try
        {
            await endpoint._app.StartAsync(ct);
        }
        catch (Exception exception)
        {
            await endpoint.DisposeAsync();
            if (exception is not (IOException or SocketException)) throw;
            throw new HostException(exception is SocketException { SocketErrorCode: SocketError.AddressNotAvailable }
                ? $"Dieser PC lässt die Adresse {address} nicht zu. Floor Zero braucht alle Adressen, die mit 127 beginnen, und ist nicht gestartet."
                : $"Port {options.Port} lässt sich nicht öffnen, vielleicht benutzt ihn ein anderes Programm. Bitte einen anderen nehmen.");
        }

        var bound = endpoint._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        endpoint._authority = new Uri(bound).Authority;
        return endpoint;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task CheckHostAsync(HttpContext context, RequestDelegate next) =>
        context.Request.Host.Value == _authority ? next(context) : EndAsync(context, StatusCodes.Status400BadRequest);

    private Task SetHeadersAsync(HttpContext context, RequestDelegate next)
    {
        _headers.Set(context.Response, _authority);
        return next(context);
    }

    private async Task EnterAsync(HttpContext context, RequestDelegate next)
    {
        if (!HttpMethods.IsPost(context.Request.Method) || context.Request.Path != "/enter")
        {
            await next(context);
            return;
        }

        var request = (EnterRequest)await AppBody.ReadAsync(context, typeof(EnterRequest));
        if (_keys.Enter(request.Ticket) is { } secret)
        {
            await AppBody.WriteAsync(context, StatusCodes.Status200OK, new EnterAnswer(secret));
        }
        else
        {
            await EndAsync(context, StatusCodes.Status401Unauthorized);
        }
    }

    private void ServePage(string folder)
    {
        if (File.Exists(Path.Combine(folder, "index.html")))
        {
            var files = new PhysicalFileProvider(folder);
            _app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files, DefaultFileNames = ["index.html"] });
            _app.UseStaticFiles(new StaticFileOptions { FileProvider = files, OnPrepareResponse = file => PageHeaders.KeepAsset(file.Context) });
        }
        else
        {
            _app.Use(TellNotBuiltAsync);
        }
    }

    private static Task TellNotBuiltAsync(HttpContext context, RequestDelegate next)
    {
        if (!HttpMethods.IsGet(context.Request.Method) || context.Request.Path != "/") return next(context);
        context.Response.ContentType = "text/plain; charset=utf-8";
        return context.Response.WriteAsync(NotBuilt);
    }

    // Nothing behind this line can be reached without the secret
    private Task CheckSecretAsync(HttpContext context, RequestDelegate next)
    {
        if (!Guarded.Any(path => context.Request.Path.StartsWithSegments(path))) return EndAsync(context, StatusCodes.Status404NotFound);
        return HasSecret(context.Request) ? next(context) : EndAsync(context, StatusCodes.Status401Unauthorized);
    }

    private bool HasSecret(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (header.StartsWith(Scheme, StringComparison.Ordinal)) return _keys.IsSecret(header[Scheme.Length..]);

        // A browser cannot send the header with a socket
        return request.Path == SocketPath && request.Headers.Origin == Url && _keys.IsSecret(request.Query["access_token"].ToString());
    }

    private static Task EndAsync(HttpContext context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private sealed record EnterRequest(string Ticket);

    private sealed record EnterAnswer(string Secret);
}
