using FloorZero.Engine.Accounts;
using FloorZero.Host;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Tests.Support;

public sealed record SampleText(string Text);

public sealed class EchoCall() : AppCall<SampleText, SampleText>(new("sample.echo"))
{
    public override Task<SampleText> RunAsync(SampleText request, CancellationToken ct) => Task.FromResult(request);
}

public sealed class RefusingCall() : AppCall<SampleText, Done>(new("sample.refuse"))
{
    public override Task<Done> RunAsync(SampleText request, CancellationToken ct) => throw new HostException(request.Text);
}

public sealed class DatabaseCall() : AppCall<SampleText, Done>(new("sample.database"))
{
    public override Task<Done> RunAsync(SampleText request, CancellationToken ct) => throw new SampleDatabaseException(request.Text);
}

public sealed class BrokenCall() : AppCall<SampleText, Done>(new("sample.break"))
{
    public override Task<Done> RunAsync(SampleText request, CancellationToken ct) => throw new InvalidOperationException(request.Text);
}

public sealed class UnwritableCall() : AppCall<Empty, SampleText>(new("sample.unwritable"))
{
    public override Task<SampleText> RunAsync(Empty request, CancellationToken ct) => Task.FromResult(new SampleText(null!));
}

public sealed class DeviceCall(
    AppState state, TimeProvider time, HostSettingsFile settings, ConnectionStringStore connections, ApiKeyStore apiKeys)
    : AppCall<Empty, SampleText>(new("sample.device"))
{
    public override Task<SampleText> RunAsync(Empty request, CancellationToken ct)
    {
        Assert.All<object>([time, settings, connections, apiKeys], Assert.NotNull);
        return Task.FromResult(new SampleText(state.Opened.Settings.DeviceName));
    }
}
