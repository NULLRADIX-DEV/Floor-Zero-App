namespace FloorZero.Tests.Support;

public sealed class FloorZeroHome : IDisposable
{
    private const string Variable = "FLOORZERO_HOME";

    private readonly TempFolder _folder = new();
    private readonly string? _original = Environment.GetEnvironmentVariable(Variable);

    public FloorZeroHome() => Environment.SetEnvironmentVariable(Variable, _folder.Path);

    public string Path => _folder.Path;

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(Variable, _original);
        _folder.Dispose();
    }
}
