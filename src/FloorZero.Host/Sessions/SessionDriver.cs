using FloorZero.Core;
using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Sessions;

// What one command shares between its sessions, and the way through one of them
public sealed class SessionDriver : IAsyncDisposable
{
    private readonly HostContext _host;
    private readonly EventOutbox _outbox;
    private readonly UsageStore _usage;
    private readonly SignedInAccount _account;

    public SessionDriver(HostContext host)
    {
        _host = host;
        var settings = host.Settings;
        Sessions = new SessionStore(host.Database, settings.CompanyId, settings.DeviceId);
        Approvals = new ApprovalStore(host.Database, settings.CompanyId);
        _usage = new UsageStore(host.Database, settings.CompanyId);
        _account = new SignedInAccount(settings.Account, host.Time);
        _outbox = new EventOutbox(host.Events, FloorZeroPaths.Outbox, host.Time);
        // Nobody else shows these
        _outbox.Problem += text => host.Error.WriteLine($"Protokoll: {text}");
        if (host.VersionWarning is { } warning)
        {
            host.Error.WriteLine(warning);
        }
    }

    public SessionStore Sessions { get; }

    public ApprovalStore Approvals { get; }

    public bool IsAccountFree
    {
        get
        {
            using var lease = _account.TryLease();
            return lease is not null;
        }
    }

    public ValueTask DisposeAsync() => _outbox.DisposeAsync();

    // Lines are the stored messages of the CEO, continues adds the request to go on
    public async Task<SessionEnding> RunAsync(
        SessionScope scope, SessionFile file, IReadOnlyList<StoredLine> lines, bool continues, TextReader? reader,
        CancellationToken ct)
    {
        var writes = new SessionWrites(_host.Error.WriteLine);
        var decisions = new SessionDecisions(Approvals, scope.Id, writes, _host.Error.WriteLine);
        var journal = new SessionJournal(_host, scope.Id, _outbox, writes, Sessions, file);
        var input = reader is null ? null : new CeoInput(reader, file, _host.Error);

        var facts = await new ClaudeRun(_host, _account, scope, file, journal, decisions).RunAsync(lines, continues, input, ct);
        var takeDown = new SessionTakeDown(_host, Sessions, _outbox, file);
        var (ending, noted) = await takeDown.RunAsync(scope, facts, writes, decisions, input, ct);
        SessionReport.Write(_host.Output, scope.Id, ending, noted, file.Unread);
        await takeDown.StepAsync(
            "Die Kosten ließen sich nicht lesen.", TimeSpan.FromSeconds(20),
            async token => SessionReport.Cost(_host.Output, await _usage.TotalAsync(scope.Id, token)));
        return ending;
    }
}
