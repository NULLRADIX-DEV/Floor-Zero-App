using System.Data.Common;

namespace FloorZero.Tests.Support;

public sealed class SampleDatabaseException(string message, string? sqlState = null) : DbException(message)
{
    public override string? SqlState => sqlState;
}
