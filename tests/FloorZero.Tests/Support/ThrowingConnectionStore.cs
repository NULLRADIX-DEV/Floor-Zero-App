using FloorZero.Host;

namespace FloorZero.Tests.Support;

public sealed class ThrowingConnectionStore : ConnectionStringStore
{
    public override string? Read() => null;

    public override void Save(string connectionString) => throw new IOException("The file is in use");
}
