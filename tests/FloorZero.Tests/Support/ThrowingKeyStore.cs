using System.Security.Cryptography;
using FloorZero.Engine.Accounts;

namespace FloorZero.Tests.Support;

public sealed class ThrowingKeyStore : ApiKeyStore
{
    public override string? Read() => throw new CryptographicException("The data is invalid");
}
