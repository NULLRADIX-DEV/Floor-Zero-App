using FloorZero.Engine;

namespace FloorZero.Tests.Support;

// The first start of a freshly built program can take far longer than any later one
public sealed class ReaderWarmUp : IAsyncLifetime
{
    public PowerShellReader Reader { get; } = new(PowerShellProgram.Path);

    public async ValueTask InitializeAsync()
    {
        foreach (var program in new[] { PowerShellProgram.Path, PowerShellProgram.Fake })
            await new PowerShellReader(program, TimeSpan.FromMinutes(1)).ReadAsync("alpha", CancellationToken.None);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
