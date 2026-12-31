using FloorZero.Engine.Accounts;

namespace FloorZero.Tests.Support;

public sealed class FixedKeyStore(string? key) : ApiKeyStore
{
    public override string? Read() => key;
}
