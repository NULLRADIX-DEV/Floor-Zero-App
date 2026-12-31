using FloorZero.Host;

namespace FloorZero.Tests.Support;

public sealed class UnreadableConnectionStore : ConnectionStringStore
{
    public override string? Read() => throw new HostException("Die gespeicherte Datenbankverbindung ist nicht lesbar, bitte neu eingeben.");

    public override void Save(string connectionString)
    {
    }
}
