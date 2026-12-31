using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class CompanyStoreTests : IAsyncLifetime
{
    private readonly DatabaseFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task Only_the_first_company_is_added_and_every_caller_gets_it()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new CompanyStore(await _fixture.OpenAsync(ct));
        Assert.Empty(await store.ListAsync(ct));
        var first = new Company(Guid.CreateVersion7(), "Acme");

        Assert.Equal(first, await store.EnsureAsync(first, ct));
        Assert.Equal(first, await store.EnsureAsync(new Company(Guid.CreateVersion7(), "Other"), ct));

        Assert.Equal([first], await store.ListAsync(ct));
    }

    [Fact]
    public async Task Callers_at_the_same_moment_get_one_company()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new CompanyStore(await _fixture.OpenAsync(ct));

        var companies = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(index => store.EnsureAsync(new Company(Guid.CreateVersion7(), $"Acme {index}"), ct)));

        Assert.Equal(Assert.Single(await store.ListAsync(ct)), Assert.Single(companies.Distinct()));
    }

    [Fact]
    public async Task Of_several_companies_only_a_known_one_is_returned()
    {
        var ct = TestContext.Current.CancellationToken;
        var database = await _fixture.OpenAsync(ct);
        await CompanySeed.AddCompanyAsync(database, ct);
        var second = await CompanySeed.AddCompanyAsync(database, ct);
        var store = new CompanyStore(database);

        Assert.Equal(second, (await store.EnsureAsync(new Company(second, "ignored"), ct)).Id);
        await Assert.ThrowsAsync<CompanyUnknownException>(() => store.EnsureAsync(new Company(Guid.CreateVersion7(), "Acme"), ct));
        Assert.Equal(2, (await store.ListAsync(ct)).Count);
    }
}
