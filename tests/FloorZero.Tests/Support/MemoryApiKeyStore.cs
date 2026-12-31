using FloorZero.Engine.Accounts;

namespace FloorZero.Tests.Support;

// Stands in outside Windows, where nothing can be protected
public sealed class MemoryApiKeyStore : ApiKeyStore
{
    private string? _value;

    public override void Save(string key) => _value = key;

    public override string? Read() => _value;

    public override void Remove() => _value = null;

    public static ApiKeyStore ForThisSystem() => OperatingSystem.IsWindows() ? new ApiKeyStore() : new MemoryApiKeyStore();
}
