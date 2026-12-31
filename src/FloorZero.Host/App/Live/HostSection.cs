using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App.Live;

public sealed class HostSection(AppState state) : LiveSection<HostView>(AppContract.Host)
{
    public override bool NeedsDatabase => false;

    public override Task<IReadOnlyList<HostView>> ReadAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<HostView>>([state.Host]);
}
