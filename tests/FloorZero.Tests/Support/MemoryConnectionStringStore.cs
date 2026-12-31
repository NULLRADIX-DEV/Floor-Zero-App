using FloorZero.Host;

namespace FloorZero.Tests.Support;

// Stands in outside Windows, where nothing can be protected
public sealed class MemoryConnectionStringStore : ConnectionStringStore
{
    private string? _value;

    public override void Save(string connectionString) => _value = connectionString;

    public override string? Read() => _value;

    public static ConnectionStringStore ForThisSystem() =>
        OperatingSystem.IsWindows() ? new ConnectionStringStore() : new MemoryConnectionStringStore();
}
