using Dapper;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class StandingApprovalsTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static readonly string FileHash = new('a', 64);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(Database Db, Guid Company, Guid Approval)> SeedAsync()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = await CompanySeed.AddCompanyAsync(db, Ct);
        return (db, company, await CompanySeed.AddApprovalAsync(db, company, Ct));
    }

    [Fact]
    public async Task Stored_rows_are_listed_by_kind()
    {
        var (db, company, approval) = await SeedAsync();
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await using (var connection = await db.OpenAsync(Ct))
        {
            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO standing_approvals (id, company_id, kind, content_hash, approval_id, created_at)
                VALUES (@second, @company, 'set-content', NULL, @approval, '2026-03-04 05:06:07'),
                    (@first, @company, '/work/build.ps1', @FileHash, @approval, '2026-03-05 05:06:07')
                """, new { first, second, company, approval, FileHash }, cancellationToken: Ct));
        }

        var listed = await new StandingApprovals(db, company).ListAsync(Ct);

        Assert.Equal(
            [
                new StandingApproval(first, new StandingKind("/work/build.ps1", FileHash), new DateTimeOffset(2026, 3, 5, 5, 6, 7, TimeSpan.Zero)),
                new StandingApproval(second, new StandingKind("set-content"), new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero)),
            ],
            listed);
    }

    [Fact]
    public async Task Added_kinds_are_listed()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);

        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"), new StandingKind("/work/build.ps1", FileHash));

        var listed = await standing.ListAsync(Ct);
        Assert.Equal([new StandingKind("/work/build.ps1", FileHash), new StandingKind("set-content")], listed.Select(row => row.Kind));
        Assert.All(listed, row => Assert.InRange(row.CreatedAt, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(5)));
    }

    [Fact]
    public async Task Same_kind_twice_is_one_row()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);

        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"), new StandingKind("set-content"));
        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"));

        Assert.Single(await standing.ListAsync(Ct));
    }

    [Fact]
    public async Task Changed_content_replaces_the_hash_and_keeps_the_id()
    {
        var (db, company, approval) = await SeedAsync();
        var later = await CompanySeed.AddApprovalAsync(db, company, Ct);
        var standing = new StandingApprovals(db, company);
        await standing.GrantAsync(db, approval, Ct, new StandingKind("/work/build.ps1", FileHash));
        var before = Assert.Single(await standing.ListAsync(Ct));
        var changed = new StandingKind("/work/build.ps1", new string('b', 64));

        await standing.GrantAsync(db, later, Ct, changed);

        var after = Assert.Single(await standing.ListAsync(Ct));
        Assert.Equal((before.Id, changed), (after.Id, after.Kind));
        Assert.True(after.CreatedAt > before.CreatedAt);
        await using var connection = await db.OpenAsync(Ct);
        Assert.Equal(later, await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            "SELECT approval_id FROM standing_approvals WHERE id = @Id", new { after.Id }, cancellationToken: Ct)));
    }

    [Fact]
    public async Task Trailing_blank_makes_another_kind()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);

        await standing.GrantAsync(db, approval, Ct, new StandingKind("npm "));
        await standing.GrantAsync(db, approval, Ct, new StandingKind("npm"));

        Assert.Equal(2, (await standing.ListAsync(Ct)).Count);
        Assert.Equal([new StandingKind("npm")], await FindAsync(db, standing, "npm"));
    }

    [Fact]
    public async Task Grants_in_opposite_order_do_not_deadlock()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        var (first, second) = (new StandingKind("acme a"), new StandingKind("acme b"));
        await using var holding = await db.OpenAsync(Ct);
        await using var holder = await holding.BeginTransactionAsync(Ct);
        await using var waiting = await db.OpenAsync(Ct);
        await using var waiter = await waiting.BeginTransactionAsync(Ct);
        await standing.AddAsync(holder, [first], approval, Ct);

        var blocked = standing.AddAsync(waiter, [second, first], approval, Ct);
        await UntilLockWaitAsync(db, waiting.ServerThread);
        await standing.AddAsync(holder, [second], approval, Ct);
        await holder.CommitAsync(Ct);
        await blocked;
        await waiter.CommitAsync(Ct);

        Assert.Equal(2, (await standing.ListAsync(Ct)).Count);
    }

    [Fact]
    public async Task Rolled_back_add_leaves_nothing()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);

        await using (var connection = await db.OpenAsync(Ct))
        await using (var transaction = await connection.BeginTransactionAsync(Ct))
        {
            await standing.AddAsync(transaction, [new StandingKind("set-content")], approval, Ct);
            await transaction.RollbackAsync(Ct);
        }

        Assert.Empty(await standing.ListAsync(Ct));
    }

    [Fact]
    public async Task Path_of_500_characters_with_umlauts_is_kept()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        var kind = new StandingKind("/work/" + new string('\u00e4', StandingKind.MaxName - 6), FileHash);

        await standing.GrantAsync(db, approval, Ct, kind);

        Assert.Equal(kind, Assert.Single(await standing.ListAsync(Ct)).Kind);
    }

    [Fact]
    public async Task Find_returns_only_the_asked_names()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"), new StandingKind("git push"),
            new StandingKind("dotnet build"));

        var found = await FindAsync(db, standing, "set-content", "dotnet build", "Git Push", "python");

        Assert.Equal([new StandingKind("dotnet build"), new StandingKind("set-content")], found.OrderBy(kind => kind.Name));
        Assert.Empty(await FindAsync(db, standing));
    }

    [Fact]
    public async Task Find_tells_the_stored_hash()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        await standing.GrantAsync(db, approval, Ct, new StandingKind("/work/b\u00fcild.ps1", FileHash));

        Assert.Equal([new StandingKind("/work/b\u00fcild.ps1", FileHash)], await FindAsync(db, standing, "/work/b\u00fcild.ps1"));
        Assert.Empty(await FindAsync(db, standing, "/work/build.ps1"));
    }

    [Fact]
    public async Task Find_sees_what_the_transaction_added()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        await using var connection = await db.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await standing.AddAsync(transaction, [new StandingKind("set-content")], approval, Ct);

        var found = await standing.FindAsync(connection, transaction, ["set-content"], Ct);

        Assert.Equal([new StandingKind("set-content")], found);
    }

    [Fact]
    public async Task Revoked_kind_is_gone()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"), new StandingKind("git push"));
        var revoked = (await standing.ListAsync(Ct)).Single(row => row.Kind.Name == "set-content");

        Assert.True(await standing.RevokeAsync(revoked.Id, Ct));

        Assert.Equal("git push", Assert.Single(await standing.ListAsync(Ct)).Kind.Name);
        Assert.Empty(await FindAsync(db, standing, "set-content"));
    }

    [Fact]
    public async Task Revoke_twice_says_no()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"));
        var id = Assert.Single(await standing.ListAsync(Ct)).Id;

        Assert.True(await standing.RevokeAsync(id, Ct));
        Assert.False(await standing.RevokeAsync(id, Ct));
    }

    [Fact]
    public async Task Kinds_of_another_company_do_not_count()
    {
        var (db, company, approval) = await SeedAsync();
        var standing = new StandingApprovals(db, company);
        var stranger = new StandingApprovals(db, await CompanySeed.AddCompanyAsync(db, Ct));
        await standing.GrantAsync(db, approval, Ct, new StandingKind("set-content"));
        var id = Assert.Single(await standing.ListAsync(Ct)).Id;

        Assert.Empty(await stranger.ListAsync(Ct));
        Assert.Empty(await FindAsync(db, stranger, "set-content"));
        Assert.False(await stranger.RevokeAsync(id, Ct));
        Assert.Single(await standing.ListAsync(Ct));
    }

    // innodb_trx is only refreshed when nobody read it for 100 ms
    private static async Task UntilLockWaitAsync(Database db, int thread)
    {
        await using var connection = await db.OpenAsync(Ct);
        await Wait.UntilAsync(async () => await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM information_schema.innodb_trx WHERE trx_state = 'LOCK WAIT' AND trx_mysql_thread_id = @thread",
            new { thread }, cancellationToken: Ct)) == 1, TimeSpan.FromMilliseconds(150));
    }

    private static async Task<IReadOnlyList<StandingKind>> FindAsync(Database db, StandingApprovals standing, params string[] names)
    {
        await using var connection = await db.OpenAsync(Ct);
        return await standing.FindAsync(connection, null, names, Ct);
    }
}
