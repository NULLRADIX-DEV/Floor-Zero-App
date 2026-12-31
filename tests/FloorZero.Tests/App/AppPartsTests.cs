using FloorZero.Host;
using FloorZero.Host.App;
using Microsoft.Extensions.DependencyInjection;

namespace FloorZero.Tests.App;

public sealed class AppPartsTests
{
    [Fact]
    public void Part_that_cannot_be_made_is_named()
    {
        using var services = new ServiceCollection().BuildServiceProvider();

        var error = Assert.Throws<HostException>(() => AppParts.Create<IBrokenPart>(typeof(AppPartsTests).Assembly, services));

        Assert.Contains(nameof(BrokenPart), error.Message);
        Assert.Contains(nameof(InvalidOperationException), error.Message);
        Assert.DoesNotContain("password", error.Message);
    }

    private interface IBrokenPart;

    private sealed class BrokenPart : IBrokenPart
    {
        public BrokenPart() => throw new InvalidOperationException("password of db.example.org");
    }
}
