using FloorZero.Data;
using FloorZero.Tests.Data;

namespace FloorZero.Tests.Support;

public static class MigratedDatabase
{
    public static async Task<Database> OpenAsync(this DatabaseFixture fixture, CancellationToken ct)
    {
        var database = fixture.Database;
        await new MigrationRunner(database).ApplyAsync(ct);
        return database;
    }
}
