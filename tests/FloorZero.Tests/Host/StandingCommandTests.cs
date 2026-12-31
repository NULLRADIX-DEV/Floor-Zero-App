using System.Globalization;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Host.Commands;
using FloorZero.Tests.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

public sealed class StandingCommandTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const string NotThere = "Diese Erlaubnis gibt es nicht.";

    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.CreateCustomTimeZone("acme", new TimeSpan(5, 45, 0), "acme", "acme");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<StandingApprovals> SeedAsync(params StandingKind[] kinds)
    {
        var db = await fixture.OpenAsync(Ct);
        var company = await CompanySeed.AddCompanyAsync(db, Ct);
        var standing = new StandingApprovals(db, company);
        await standing.GrantAsync(db, await CompanySeed.AddApprovalAsync(db, company, Ct), Ct, kinds);
        return standing;
    }

    private static async Task<(int Code, string[] Lines)> RunAsync(StandingApprovals standing, params string[] arguments)
    {
        var output = new StringWriter();
        var code = await new StandingCommand(standing, output, Zone).RunAsync(arguments, Ct);
        return (code, output.ToString().Split(output.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Since(StandingApproval approval) =>
        "seit " + approval.CreatedAt.ToOffset(Zone.BaseUtcOffset).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public async Task List_shows_id_kind_and_time()
    {
        var standing = await SeedAsync(new StandingKind("set-content"),
            new StandingKind("/work/build.ps1", "0123456789ab" + new string('c', 52)));
        var listed = await standing.ListAsync(Ct);

        var (code, lines) = await RunAsync(standing);

        Assert.Equal(0, code);
        Assert.Equal(
            [
                $"{listed[0].Id}  /work/build.ps1 0123456789ab  {Since(listed[0])}",
                $"{listed[1].Id}  set-content  {Since(listed[1])}",
            ],
            lines);
    }

    [Fact]
    public async Task Empty_list_says_so()
    {
        var (code, lines) = await RunAsync(await SeedAsync());

        Assert.Equal(0, code);
        Assert.Equal(["Keine dauerhaften Erlaubnisse."], lines);
    }

    [Fact]
    public async Task Revoke_removes_and_names_the_kind()
    {
        var standing = await SeedAsync(new StandingKind("set-content"), new StandingKind("git push"));
        var revoked = (await standing.ListAsync(Ct)).Single(row => row.Kind.Name == "set-content");

        var (code, lines) = await RunAsync(standing, "revoke", revoked.Id.ToString());

        Assert.Equal(0, code);
        Assert.Equal(["set-content wird ab jetzt wieder gefragt."], lines);
        Assert.Equal("git push", Assert.Single(await standing.ListAsync(Ct)).Kind.Name);
    }

    [Fact]
    public async Task Unknown_id_exits_1()
    {
        var standing = await SeedAsync(new StandingKind("set-content"));

        var (code, lines) = await RunAsync(standing, "revoke", Guid.NewGuid().ToString());

        Assert.Equal(1, code);
        Assert.Equal([NotThere], lines);
        Assert.Single(await standing.ListAsync(Ct));
    }

    [Fact]
    public async Task Broken_id_exits_1()
    {
        var (code, lines) = await RunAsync(await SeedAsync(), "revoke", "acme");

        Assert.Equal(1, code);
        Assert.Equal([NotThere], lines);
    }

    [Theory]
    [InlineData("revoke")]
    [InlineData("delete")]
    [InlineData("revoke", "a", "b")]
    public async Task Wrong_call_shows_the_usage(params string[] arguments)
    {
        var (code, lines) = await RunAsync(await SeedAsync(), arguments);

        Assert.Equal(1, code);
        Assert.Equal(["floorzero standing", "floorzero standing revoke <id>"], lines);
    }
}
