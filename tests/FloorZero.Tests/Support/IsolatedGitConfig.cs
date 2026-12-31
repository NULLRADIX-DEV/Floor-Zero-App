namespace FloorZero.Tests.Support;

// The same for every git call of the process, so only for the collection that runs alone
public sealed class IsolatedGitConfig : IDisposable
{
    private readonly OwnGitConfig _config = new();
    private readonly Dictionary<string, string?> _originals;

    public IsolatedGitConfig()
    {
        _originals = _config.Variables.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        foreach (var (name, value) in _config.Variables)
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }

    public string Path => _config.Path;

    public void Dispose()
    {
        foreach (var (name, value) in _originals)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        _config.Dispose();
    }
}
