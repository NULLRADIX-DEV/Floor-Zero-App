using System.Data.Common;

namespace FloorZero.Tests.Support;

// What a database would throw
internal sealed class FakeDbException(string message) : DbException(message);
