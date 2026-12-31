using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class ProjectsContract : FirmContract
{
    private static readonly ProjectPlace Shop = new("shop", "https://example.org/acme/shop.git", @"C:\work\shop");
    private static readonly ProjectPlace Docs = new("docs", "https://example.org/acme/docs.git", @"C:\work\docs");

    private Task ReplaceAsync(Guid device, params ProjectPlace[] places) => Stores.Projects.ReplaceAsync(device, places, Ct);

    [Fact]
    public async Task Replace_drops_places_that_are_gone()
    {
        await ReplaceAsync(Device, Shop, Docs);
        await ReplaceAsync(OtherDevice, Docs);

        await ReplaceAsync(Device, Shop);

        var projects = await Stores.Projects.ListAsync(Ct);
        Assert.Equal([Device], projects.Single(project => project.Name == "shop").Paths.Keys);
        Assert.Equal([OtherDevice], projects.Single(project => project.Name == "docs").Paths.Keys);

        await ReplaceAsync(OtherDevice);

        var emptied = (await Stores.Projects.ListAsync(Ct)).Single(project => project.Name == "docs");
        Assert.Empty(emptied.Paths);
        Assert.Equal(emptied.Id, (await Stores.Projects.FindAsync(emptied.Id, Ct))!.Id);
    }

    [Fact]
    public async Task Same_remote_on_two_devices_is_one_project()
    {
        await ReplaceAsync(Device, Shop);
        await ReplaceAsync(OtherDevice, Shop with { Path = @"C:\work\shop2" });

        var project = Assert.Single(await Stores.Projects.ListAsync(Ct));

        Assert.Equal((Shop.Path, @"C:\work\shop2"), (project.Paths[Device], project.Paths[OtherDevice]));
        Assert.Equal((Shop.Name, Shop.Remote), (project.Name, project.Remote));
        Assert.Null(await Stores.Projects.FindAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task Same_remote_in_another_case_is_one_project()
    {
        await ReplaceAsync(Device, Shop);
        await ReplaceAsync(OtherDevice, Shop with { Remote = Shop.Remote.ToUpperInvariant() });

        Assert.Equal(2, Assert.Single(await Stores.Projects.ListAsync(Ct)).Paths.Count);
    }

    [Fact]
    public async Task Of_two_clones_the_last_one_counts()
    {
        await ReplaceAsync(Device, Shop, Shop with { Path = @"C:\work\shop2" }, Docs);

        var projects = await Stores.Projects.ListAsync(Ct);

        Assert.Equal(@"C:\work\shop2", projects.Single(project => project.Name == "shop").Paths[Device]);
        Assert.Equal(Docs.Path, projects.Single(project => project.Name == "docs").Paths[Device]);
    }

    [Fact]
    public async Task Projects_come_by_name()
    {
        await ReplaceAsync(Device, Shop, Docs);

        Assert.Equal(["docs", "shop"], (await Stores.Projects.ListAsync(Ct)).Select(project => project.Name));
    }

    [Fact]
    public async Task Two_projects_of_one_name_are_both_found()
    {
        var other = Shop with { Remote = "https://example.org/blocked/shop.git", Path = @"C:\work\shop2" };
        await ReplaceAsync(Device, Shop, other, Docs);

        Assert.Equal(2, (await Stores.Projects.FindAsync("SHOP", Ct)).Count);
        Assert.Equal(other.Remote, Assert.Single(await Stores.Projects.FindAsync(other.Remote.ToUpperInvariant(), Ct)).Remote);
        Assert.Empty(await Stores.Projects.FindAsync("sho", Ct));
    }
}
