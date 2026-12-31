using System.Security.Cryptography;
using System.Text;
using Dapper;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class ApprovalStoreTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Hash(string call) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(call)));

    private async Task<(Database Db, Guid Company, Guid Session)> SeedAsync()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = await CompanySeed.AddCompanyAsync(db, Ct);
        return (db, company, await CompanySeed.AddSessionAsync(db, company, Ct));
    }

    [Fact]
    public async Task First_ask_creates_an_open_request()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);

        var answer = await store.AskAsync(session, Hash("git push"), "git push origin main", [], Ct);

        Assert.Equal(ApprovalAnswer.Open, answer);
        var open = Assert.Single(await store.ListOpenAsync(Ct));
        Assert.Equal((session, "git push origin main"), (open.SessionId, open.Summary));
    }

    [Fact]
    public async Task Open_requests_of_ended_sessions_leave_the_list()
    {
        var (db, company, ended) = await SeedAsync();
        var parked = await CompanySeed.AddSessionAsync(db, company, Ct);
        var store = new ApprovalStore(db, company);
        await store.AskAsync(ended, Hash("call"), "of the ended session", [], Ct);
        await store.AskAsync(parked, Hash("call"), "of the parked session", [], Ct);

        await using var connection = await db.OpenAsync(Ct);
        await connection.ExecuteAsync("UPDATE sessions SET state = IF(id = @ended, 'ended', 'parked') WHERE company_id = @company", new { ended, company });

        Assert.Equal("of the parked session", Assert.Single(await store.ListOpenAsync(Ct)).Summary);
    }

    [Fact]
    public async Task Two_asks_create_one_request()
    {
        var (db, company, session) = await SeedAsync();
        var (first, second) = (new ApprovalStore(db, company), new ApprovalStore(db, company));

        for (var round = 0; round < 10; round++)
        {
            var hash = Hash($"call {round}");
            var answers = await Task.WhenAll(first.AskAsync(session, hash, "call", [], Ct), second.AskAsync(session, hash, "call", [], Ct));
            Assert.All(answers, answer => Assert.Equal(ApprovalAnswer.Open, answer));
        }

        Assert.Equal(10, (await first.ListOpenAsync(Ct)).Count);
    }

    [Fact]
    public async Task Hash_case_does_not_matter()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);

        await store.AskAsync(session, Hash("call").ToLowerInvariant(), "call", [], Ct);
        await store.AskAsync(session, Hash("call").ToUpperInvariant(), "call", [], Ct);

        Assert.Single(await store.ListOpenAsync(Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("sha256:0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("zzzz000000000000000000000000000000000000000000000000000000000000")]
    public async Task Malformed_hash_is_refused(string hash)
    {
        var (db, company, session) = await SeedAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => new ApprovalStore(db, company).AskAsync(session, hash, "call", [], Ct));
    }

    [Fact]
    public async Task Granted_approval_is_used_once_even_with_two_callers()
    {
        var (db, company, session) = await SeedAsync();
        var (first, second) = (new ApprovalStore(db, company), new ApprovalStore(db, company));

        for (var round = 0; round < 10; round++)
        {
            var hash = Hash($"call {round}");
            await first.AskAsync(session, hash, "call", [], Ct);
            await first.DecideAsync((await first.ListOpenAsync(Ct)).Single().Id, true, Ct);

            var answers = await Task.WhenAll(first.AskAsync(session, hash, "call", [], Ct), second.AskAsync(session, hash, "call", [], Ct));

            Assert.Equal(1, answers.Count(answer => answer == ApprovalAnswer.Granted));
            Assert.Equal(1, answers.Count(answer => answer == ApprovalAnswer.Open));
            await first.DecideAsync((await first.ListOpenAsync(Ct)).Single().Id, false, Ct);
        }
    }

    [Fact]
    public async Task Used_approval_needs_a_new_request()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        var hash = Hash("call");
        await store.AskAsync(session, hash, "call", [], Ct);
        await store.DecideAsync((await store.ListOpenAsync(Ct)).Single().Id, true, Ct);

        Assert.Equal(ApprovalAnswer.Granted, await store.AskAsync(session, hash, "call", [], Ct));
        Assert.Equal(ApprovalAnswer.Open, await store.AskAsync(session, hash, "call", [], Ct));
        Assert.Single(await store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Ask_cancelled_while_waiting_keeps_the_grant()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        var hash = Hash("call");
        await store.AskAsync(session, hash, "call", [], Ct);
        await store.DecideAsync((await store.ListOpenAsync(Ct)).Single().Id, true, Ct);

        await using (var blocker = await db.OpenAsync(Ct))
        {
            await using var row = await blocker.BeginTransactionAsync(Ct);
            await blocker.ExecuteAsync("SELECT id FROM sessions WHERE id = @session FOR UPDATE", new { session }, row);
            using var cancel = new CancellationTokenSource();
            var ask = store.AskAsync(session, hash, "call", [], cancel.Token);
            await Task.Delay(500, Ct);
            Assert.False(ask.IsCompleted);

            await cancel.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ask.WaitAsync(TimeSpan.FromSeconds(20), Ct));
        }


        Assert.Equal(ApprovalAnswer.Granted, await store.AskAsync(session, hash, "call", [], Ct));
    }

    [Fact]
    public async Task Refused_stays_refused()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        var hash = Hash("call");
        await store.AskAsync(session, hash, "call", [], Ct);
        await store.DecideAsync((await store.ListOpenAsync(Ct)).Single().Id, false, Ct);

        Assert.Equal(ApprovalAnswer.Refused, await store.AskAsync(session, hash, "call", [], Ct));
        Assert.Equal(ApprovalAnswer.Refused, await store.AskAsync(session, hash, "call", [], Ct));
        Assert.Empty(await store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Decide_works_once()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        await store.AskAsync(session, Hash("call"), "call", [], Ct);
        var id = (await store.ListOpenAsync(Ct)).Single().Id;

        await store.DecideAsync(id, true, Ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DecideAsync(id, false, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DecideAsync(Guid.NewGuid(), true, Ct));
        Assert.Equal(ApprovalAnswer.Granted, await store.AskAsync(session, Hash("call"), "call", [], Ct));
    }

    [Fact]
    public async Task Other_company_is_invisible()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        var stranger = new ApprovalStore(db, await CompanySeed.AddCompanyAsync(db, Ct));
        await store.AskAsync(session, Hash("call"), "call", [], Ct);
        var id = (await store.ListOpenAsync(Ct)).Single().Id;

        Assert.Empty(await stranger.ListOpenAsync(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => stranger.DecideAsync(id, true, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => stranger.AskAsync(session, Hash("call"), "call", [], Ct));
        Assert.Equal(ApprovalAnswer.Open, await store.AskAsync(session, Hash("call"), "call", [], Ct));
    }

    [Fact]
    public async Task Requests_of_two_sessions_stay_apart()
    {
        var (db, company, first) = await SeedAsync();
        var second = await CompanySeed.AddSessionAsync(db, company, Ct);
        var store = new ApprovalStore(db, company);
        var hash = Hash("call");

        await store.AskAsync(first, hash, "first", [], Ct);
        await store.AskAsync(second, hash, "second", [], Ct);
        var open = await store.ListOpenAsync(Ct);
        await store.DecideAsync(open.Single(a => a.SessionId == first).Id, true, Ct);

        Assert.Equal(2, open.Count);
        Assert.Equal(ApprovalAnswer.Open, await store.AskAsync(second, hash, "second", [], Ct));
        Assert.Equal(ApprovalAnswer.Granted, await store.AskAsync(first, hash, "first", [], Ct));
        Assert.Equal(ApprovalAnswer.Open, await store.AskAsync(first, hash, "first", [], Ct));
    }

    [Fact]
    public async Task Decision_is_untold_until_marked()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        await store.AskAsync(session, Hash("one"), "first call", [], Ct);
        await store.AskAsync(session, Hash("two"), "second call", [], Ct);
        Assert.Empty(await store.ListUntoldAsync(session, Ct));
        var first = (await store.ListOpenAsync(Ct)).Single(approval => approval.Summary == "first call").Id;

        Assert.Equal(session, await store.DecideAsync(first, false, Ct));

        Assert.Equal(new DecidedApproval(first, false, "first call"), Assert.Single(await store.ListUntoldAsync(session, Ct)));
        await store.MarkToldAsync(first, Ct);
        Assert.Empty(await store.ListUntoldAsync(session, Ct));
    }

    [Fact]
    public async Task Unknown_session_throws_and_never_grants()
    {
        var db = await fixture.OpenAsync(Ct);
        var store = new ApprovalStore(db, await CompanySeed.AddCompanyAsync(db, Ct));

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AskAsync(Guid.NewGuid(), Hash("call"), "call", [], Ct));
    }

    [Fact]
    public async Task Summary_is_redacted_and_cut()
    {
        var (db, company, session) = await SeedAsync();
        var store = new ApprovalStore(db, company);
        var token = "gh" + "p_" + new string('a', 20) + new string('B', 16);

        await store.AskAsync(session, Hash("call"), $"push with {token} " + new string('x', 100_000), [], Ct);

        var summary = Assert.Single(await store.ListOpenAsync(Ct)).Summary;
        Assert.DoesNotContain(token, summary);
        Assert.Equal(65536, Encoding.UTF8.GetByteCount(summary));
    }
}
