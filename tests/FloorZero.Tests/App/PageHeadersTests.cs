using FloorZero.Host.App;
using FloorZero.Host.App.Radio;
using Microsoft.AspNetCore.Http;

namespace FloorZero.Tests.App;

public sealed class PageHeadersTests
{
    [Fact]
    public void Shown_origin_fills_pictures_videos_and_frames_only()
    {
        const string origin = "http://127.0.0.1:2";
        var context = new DefaultHttpContext();

        new PageHeaders([origin]).Set(context.Response, "127.0.0.1:1");

        var rules = context.Response.Headers.ContentSecurityPolicy.ToString().Split("; ");
        var media = $"media-src 'self' {string.Join(' ', RadioHosts.Origins)} {origin}";
        Assert.Equal([$"frame-src {origin}", $"img-src 'self' {origin}", media], rules.Where(rule => rule.Contains(origin)).Order());
        Assert.Contains("script-src 'self'", rules);
        Assert.Contains("connect-src 'self' ws://127.0.0.1:1", rules);
    }
}
