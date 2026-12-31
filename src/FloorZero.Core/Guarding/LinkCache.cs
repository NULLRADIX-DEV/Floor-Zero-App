namespace FloorZero.Core.Guarding;

public sealed class LinkCache
{
    private readonly Dictionary<string, string> _resolved = new(StringComparer.Ordinal);

    public string Resolve(string path)
    {
        if (_resolved.TryGetValue(path, out var known)) return known;
        return _resolved[path] = GuardPath.Resolve(path);
    }
}
