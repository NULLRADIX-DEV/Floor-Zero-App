using FloorZero.Host.App;
using FloorZero.Host.App.Radio;
using Microsoft.AspNetCore.Http;

namespace FloorZero.Tests.App;

public sealed class RadioHostsTests
{
    [Fact]
    public void Every_station_uses_https()
    {
        Assert.NotEmpty(RadioHosts.Origins);
        Assert.All(RadioHosts.Origins, origin => Assert.StartsWith("https://", origin));
    }

    [Fact]
    public void Page_allows_only_the_hosts_of_the_list()
    {
        var context = new DefaultHttpContext();

        new PageHeaders([]).Set(context.Response, "127.0.0.1:1");

        var rules = context.Response.Headers.ContentSecurityPolicy.ToString().Split("; ");
        var media = Assert.Single(rules, rule => rule.StartsWith("media-src "));
        Assert.Equal(["media-src", "'self'", .. Hosts], media.Split(' '));
        Assert.All(Hosts, host => Assert.Single(rules, rule => rule.Contains(host)));
        Assert.Contains("connect-src 'self' ws://127.0.0.1:1", rules);
        Assert.DoesNotContain(rules, rule => rule.StartsWith("frame-src"));
    }

    private static readonly string[] Hosts =
    [
        "https://relax.stream.publicradio.org",
        "https://stream.radioparadise.com",
        "https://peacefulpiano.stream.publicradio.org",
        "https://favorites.stream.publicradio.org",
    ];
}
