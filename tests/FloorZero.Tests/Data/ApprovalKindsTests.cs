using System.Security.Cryptography;
using System.Text;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class ApprovalKindsTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static readonly StandingKind Write = new("set-content");
    private static readonly StandingKind Test = new("dotnet test");
    private static readonly StandingKind Script = new("/work/build.ps1", new string('a', 64));
    private static readonly StandingKind ChangedScript = Script with { ContentHash = new string('b', 64) };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Grant_makes_all_kinds_standing()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write, Script);

        var standing = await world.Standing.ListAsync(Ct);

        Assert.Equal([Script, Write], standing.Select(row => row.Kind));
        Assert.Empty(await world.Store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Standing_kinds_are_granted_in_another_session()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write, Test);

        var answer = await world.AskAsync("other call", await world.SessionAsync(), Test, Write);

        Assert.Equal(ApprovalAnswer.Granted, answer);
        Assert.Empty(await world.Store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task One_missing_kind_opens_a_request()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write);

        var answer = await world.AskAsync("other call", world.Session, Write, Test);

        Assert.Equal(ApprovalAnswer.Open, answer);
        Assert.Equal([new RequestedKind(Write, false), new RequestedKind(Test, false)], Assert.Single(await world.Store.ListOpenAsync(Ct)).Kinds);
    }

    [Fact]
    public async Task Granted_kinds_are_not_used_up()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write);

        for (var round = 0; round < 3; round++) Assert.Equal(ApprovalAnswer.Granted, await world.AskAsync("call", world.Session, Write));
    }

    [Fact]
    public async Task Revoked_kind_is_asked_again_at_once()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write);

        await world.RevokeAllAsync();

        Assert.Equal(ApprovalAnswer.Open, await world.AskAsync("other call", world.Session, Write));
    }

    [Fact]
    public async Task Grant_before_the_revoke_does_not_count_after_it()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write);

        await world.RevokeAllAsync();

        Assert.Equal(ApprovalAnswer.Open, await world.AskAsync("call", world.Session, Write));
    }

    [Fact]
    public async Task Covered_request_leaves_the_list()
    {
        var world = await SeedAsync();
        await world.AskAsync("waiting", await world.SessionAsync(), Write);

        await world.GrantAsync("call", Write);

        Assert.Empty(await world.Store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Covered_request_comes_back_after_a_revoke()
    {
        var world = await SeedAsync();
        await world.AskAsync("waiting", await world.SessionAsync(), Write);
        await world.GrantAsync("call", Write);

        await world.RevokeAllAsync();

        Assert.Single(await world.Store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Changed_file_is_marked()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Script);

        var answer = await world.AskAsync("after the change", world.Session, ChangedScript, Test);

        Assert.Equal(ApprovalAnswer.Open, answer);
        Assert.Equal([new RequestedKind(ChangedScript, true), new RequestedKind(Test, false)], Assert.Single(await world.Store.ListOpenAsync(Ct)).Kinds);
    }

    [Fact]
    public async Task Older_request_for_a_file_leaves_the_list_when_a_newer_one_exists()
    {
        var world = await SeedAsync();
        await world.AskAsync("old", world.Session, Script);
        await world.AskAsync("new", world.Session, ChangedScript);

        var open = Assert.Single(await world.Store.ListOpenAsync(Ct));

        Assert.Equal("new", open.Summary);
    }

    [Fact]
    public async Task Older_request_stays_away_after_the_newer_one_was_allowed()
    {
        var world = await SeedAsync();
        await world.AskAsync("old", world.Session, Script);

        await world.GrantAsync("new", ChangedScript);

        Assert.Empty(await world.Store.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Older_request_comes_back_when_its_content_is_asked_again()
    {
        var world = await SeedAsync();
        await world.AskAsync("old", world.Session, Script);
        await world.AskAsync("new", world.Session, ChangedScript);

        await world.AskAsync("old", world.Session, Script);

        Assert.Equal("old", Assert.Single(await world.Store.ListOpenAsync(Ct)).Summary);
    }

    [Fact]
    public async Task Refusal_stays_for_this_call_when_the_kind_is_allowed_later()
    {
        var world = await SeedAsync();
        await world.AskAsync("refused", world.Session, Write);
        await world.DecideAsync(granted: false);

        await world.GrantAsync("call", Write);

        Assert.Equal(ApprovalAnswer.Refused, await world.AskAsync("refused", world.Session, Write));
        Assert.Equal(ApprovalAnswer.Granted, await world.AskAsync("other", world.Session, Write));
    }

    [Fact]
    public async Task Grant_without_kinds_counts_once()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call");

        Assert.Equal(ApprovalAnswer.Granted, await world.AskAsync("call", world.Session));
        Assert.Equal(ApprovalAnswer.Open, await world.AskAsync("call", world.Session));
        Assert.Empty(await world.Standing.ListAsync(Ct));
    }

    [Fact]
    public async Task Kinds_of_another_company_do_not_count()
    {
        var world = await SeedAsync();
        await world.GrantAsync("call", Write);
        var stranger = await SeedAsync();

        Assert.Equal(ApprovalAnswer.Open, await stranger.AskAsync("call", stranger.Session, Write));
    }

    [Fact]
    public async Task Failed_grant_leaves_the_request_open()
    {
        var world = await SeedAsync();
        var tooLong = new StandingKind(new string('x', StandingKind.MaxName + 1));
        await world.AskAsync("call", world.Session, Write, tooLong);

        await Assert.ThrowsAnyAsync<Exception>(() => world.DecideAsync(granted: true));

        Assert.Single(await world.Store.ListOpenAsync(Ct));
        Assert.Empty(await world.Standing.ListAsync(Ct));
    }

    [Fact]
    public async Task Session_is_told_about_granted_kinds()
    {
        var world = await SeedAsync();
        await world.AskAsync("call", world.Session, Write);
        await world.DecideAsync(granted: true);

        var told = Assert.Single(await world.Store.ListUntoldAsync(world.Session, Ct));
        await world.Store.MarkToldAsync(told.Id, Ct);

        Assert.True(told.Granted);
        Assert.Empty(await world.Store.ListUntoldAsync(world.Session, Ct));
    }

    [Fact]
    public async Task Session_is_told_when_its_request_is_covered()
    {
        var world = await SeedAsync();
        var waiting = await world.SessionAsync();
        await world.AskAsync("waiting", waiting, Write);
        Assert.Empty(await world.Store.ListUntoldAsync(waiting, Ct));

        await world.GrantAsync("call", Write);
        var told = Assert.Single(await world.Store.ListUntoldAsync(waiting, Ct));
        await world.Store.MarkToldAsync(told.Id, Ct);

        Assert.Equal((true, "waiting"), (told.Granted, told.Summary));
        Assert.Empty(await world.Store.ListUntoldAsync(waiting, Ct));
    }

    [Fact]
    public async Task Refusal_after_a_covered_grant_is_told_too()
    {
        var world = await SeedAsync();
        var waiting = await world.SessionAsync();
        await world.AskAsync("waiting", waiting, Write);
        await world.GrantAsync("call", Write);
        await world.Store.MarkToldAsync(Assert.Single(await world.Store.ListUntoldAsync(waiting, Ct)).Id, Ct);
        await world.RevokeAllAsync();

        await world.DecideAsync(granted: false);

        Assert.False(Assert.Single(await world.Store.ListUntoldAsync(waiting, Ct)).Granted);
    }

    private async Task<World> SeedAsync()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = await CompanySeed.AddCompanyAsync(db, Ct);
        return new World(db, company, new ApprovalStore(db, company), new StandingApprovals(db, company),
            await CompanySeed.AddSessionAsync(db, company, Ct));
    }

    private sealed record World(Database Db, Guid Company, ApprovalStore Store, StandingApprovals Standing, Guid Session)
    {
        public Task<Guid> SessionAsync() => CompanySeed.AddSessionAsync(Db, Company, Ct);

        public Task<ApprovalAnswer> AskAsync(string call, Guid session, params StandingKind[] kinds) =>
            Store.AskAsync(session, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(call))), call, kinds, Ct);

        // Decides the only open request
        public async Task DecideAsync(bool granted) => await Store.DecideAsync(Assert.Single(await Store.ListOpenAsync(Ct)).Id, granted, Ct);

        // A request of its own session, so requests that wait stay as they are
        public async Task GrantAsync(string call, params StandingKind[] kinds)
        {
            var session = kinds.Length == 0 ? Session : await SessionAsync();
            await AskAsync(call, session, kinds);
            await Store.DecideAsync((await Store.ListOpenAsync(Ct)).Single(open => open.SessionId == session).Id, true, Ct);
        }

        public async Task RevokeAllAsync()
        {
            foreach (var row in await Standing.ListAsync(Ct)) await Standing.RevokeAsync(row.Id, Ct);
        }
    }
}
