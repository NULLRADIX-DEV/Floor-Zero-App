using System.Net;
using FloorZero.Core.Guarding;
using FloorZero.Core.Text;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace FloorZero.Host.Guarding;

public sealed class GuardEndpoint : IAsyncDisposable
{
    private const long MaxBody = 10 * 1024 * 1024;
    private const string Scheme = "Bearer ";

    private readonly GuardSessions _sessions;
    private readonly GuardDecider _decider;
    private readonly WebApplication _app;
    private readonly CancellationTokenSource _stopped = new();
    private string _authority = string.Empty;

    private GuardEndpoint(GuardSessions sessions, GuardDecider decider)
    {
        _sessions = sessions;
        _decider = decider;

        // No configuration source can add an address
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 0);
            options.Limits.MaxRequestBodySize = MaxBody;
        });
        _app = builder.Build();
        _app.Run(HandleAsync);
        _app.Lifetime.ApplicationStopping.Register(_stopped.Cancel);
    }

    // Trouble that only the guarded session would notice
    public event Action<Guid, string>? Problem;

    public string Url => $"http://{_authority}";

    // No call is answered any more
    public CancellationToken Stopped => _stopped.Token;

    public static async Task<GuardEndpoint> StartAsync(GuardSessions sessions, GuardDecider decider, CancellationToken ct)
    {
        var endpoint = new GuardEndpoint(sessions, decider);
        await endpoint._app.StartAsync(ct);
        var address = endpoint._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        endpoint._authority = $"127.0.0.1:{new Uri(address).Port}";
        return endpoint;
    }

    public async ValueTask DisposeAsync()
    {
        await _stopped.CancelAsync();
        await _app.DisposeAsync();
    }

    private async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;
        if (request.Host.Value != _authority)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        else if (!HttpMethods.IsPost(request.Method) || request.Path.Value != "/guard")
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
        }
        else if (FindSession(request) is not var (sessionId, scope))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }
        else
        {
            await AnswerAsync(context, sessionId, scope);
        }
    }

    private (Guid Id, GuardScope Scope)? FindSession(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith(Scheme, StringComparison.Ordinal) ? _sessions.Find(header[Scheme.Length..]) : null;
    }

    private async Task AnswerAsync(HttpContext context, Guid sessionId, GuardScope scope)
    {
        HookRequest? call = null;
        GuardDecision decision;
        try
        {
            call = await HookRequest.ReadAsync(context.Request.Body, sessionId, context.RequestAborted);
            if (call is null)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            decision = await DecideAsync(sessionId, scope, call, context.RequestAborted);
            if (decision.Rule == "error") Report(sessionId, decision.Reason);
        }
        catch (BadHttpRequestException exception)
        {
            context.Response.StatusCode = exception.StatusCode;
            return;
        }
        catch (Exception exception)
        {
            Report(sessionId, $"Der Wächter konnte einen Aufruf nicht prüfen ({exception.GetType().Name}). Er wurde abgelehnt.");
            if (call is null)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return;
            }

            decision = Decisions.Deny("error", exception is TimeoutException
                ? "Der Wächter hat das Zeitlimit überschritten. Mach den Aufruf kleiner, einen Push zum Beispiel in mehreren Schritten."
                : "Der Wächter konnte den Aufruf nicht prüfen.");
        }

        await context.Response.WriteAsJsonAsync(
            new { @event = call.Stage.ToString(), decision = Word(call.Stage, decision.Verdict), reason = decision.Reason },
            context.RequestAborted);
    }

    private async Task<GuardDecision> DecideAsync(Guid sessionId, GuardScope scope, HookRequest call, CancellationToken ct)
    {
        var first = call.Stage == HookStage.PreToolUse;
        if (call.Request is null || first && string.IsNullOrEmpty(call.ToolUseId))
            return Decisions.Deny("input", "Die Eingabe des Aufrufs ist nicht lesbar.");
        var decision = await _decider.DecideAsync(sessionId, call.Request, scope, call.Stage, ct);
        if (first && decision.Verdict != Verdict.Deny) _sessions.RememberAsked(sessionId, call.ToolUseId!);
        return decision;
    }

    private static string Word(HookStage stage, Verdict verdict) => (stage, verdict) switch
    {
        (HookStage.PreToolUse, Verdict.AskCeo) => "ask",
        (HookStage.PermissionRequest, Verdict.Allow) => "allow",
        _ => "deny",
    };

    private void Report(Guid sessionId, string text)
    {
        try
        {
            Problem?.Invoke(sessionId, SecretRedactor.Redact(text));
        }
        catch (Exception)
        {
            // A listener must not change the answer
        }
    }
}
