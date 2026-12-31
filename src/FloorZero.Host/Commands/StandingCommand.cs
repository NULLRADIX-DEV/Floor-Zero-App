using System.Globalization;
using FloorZero.Data;

namespace FloorZero.Host.Commands;

public sealed class StandingCommand(StandingApprovals standing, TextWriter output, TimeZoneInfo? zone = null)
{
    private const int ShownHashLength = 12;

    private readonly TimeZoneInfo _zone = zone ?? TimeZoneInfo.Local;

    public Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct) => arguments switch
    {
        [] => ListAsync(ct),
        ["revoke", var id] => RevokeAsync(id, ct),
        _ => ShowUsageAsync(),
    };

    private async Task<int> ListAsync(CancellationToken ct)
    {
        var approvals = await standing.ListAsync(ct);
        if (approvals.Count == 0) await output.WriteLineAsync("Keine dauerhaften Erlaubnisse.");
        foreach (var approval in approvals) await output.WriteLineAsync(Line(approval));
        return 0;
    }

    private async Task<int> RevokeAsync(string id, CancellationToken ct)
    {
        var approval = Guid.TryParse(id, out var parsed)
            ? (await standing.ListAsync(ct)).SingleOrDefault(row => row.Id == parsed)
            : null;
        if (approval is null || !await standing.RevokeAsync(approval.Id, ct))
        {
            await output.WriteLineAsync("Diese Erlaubnis gibt es nicht.");
            return 1;
        }

        await output.WriteLineAsync($"{approval.Kind.Name} wird ab jetzt wieder gefragt.");
        return 0;
    }

    private async Task<int> ShowUsageAsync()
    {
        await output.WriteLineAsync("floorzero standing");
        await output.WriteLineAsync("floorzero standing revoke <id>");
        return 1;
    }

    private string Line(StandingApproval approval)
    {
        var kind = approval.Kind.ContentHash is { } hash ? $"{approval.Kind.Name} {hash[..ShownHashLength]}" : approval.Kind.Name;
        var since = TimeZoneInfo.ConvertTime(approval.CreatedAt, _zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return $"{approval.Id}  {kind}  seit {since}";
    }
}
