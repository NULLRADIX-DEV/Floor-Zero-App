using System.Net;
using FloorZero.Host.App;

namespace FloorZero.Tests.App;

public sealed class LoopbackAddressTests
{
    [Fact]
    public void Address_is_a_random_one_of_this_pc()
    {
        var addresses = Enumerable.Range(0, 2000).Select(_ => LoopbackAddress.New()).ToList();

        Assert.All(addresses, address =>
        {
            var parts = address.GetAddressBytes();
            Assert.Equal((4, 127), (parts.Length, parts[0]));
            Assert.InRange(parts[3], 1, 254);
            Assert.NotEqual(IPAddress.Loopback, address);
        });
        Assert.InRange(addresses.Distinct().Count(), 1990, 2000);
    }
}
