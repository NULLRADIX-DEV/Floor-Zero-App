using FloorZero.Core.Repos;

namespace FloorZero.Tests.Core;

public sealed class RemoteAddressTests
{
    [Theory]
    [InlineData("https://github.com/Octo/Widget.git", "github.com/octo/widget")]
    [InlineData("https://user:token@github.com/octo/widget/", "github.com/octo/widget")]
    [InlineData("git@github.com:octo/widget.git", "github.com/octo/widget")]
    [InlineData("https://user:tok-en_1@github.com/octo/w", "github.com/octo/w")]
    [InlineData("ssh://git@github.com:22/octo/widget", "github.com/octo/widget")]
    [InlineData("github.com:/octo/widget", "github.com/octo/widget")]
    [InlineData("https://git.corp.example/team/group/app", "git.corp.example/team/group/app")]
    public void Parses_known_forms(string url, string key) =>
        Assert.Equal(key, RemoteAddress.Parse(url)?.Key);

    [Theory]
    [InlineData("")]
    [InlineData("ext::sh -c evil")]
    [InlineData("file:///tmp/repo")]
    [InlineData("http://github.com/octo/widget")]
    [InlineData("git://github.com/octo/widget")]
    [InlineData("../other")]
    [InlineData("/srv/repo")]
    [InlineData("C:/repos/widget")]
    [InlineData(@"C:\repos\widget")]
    [InlineData("https://github.com")]
    [InlineData("https://github.com/octo")]
    [InlineData("https://github.com//octo/widget")]
    [InlineData("https://github.com/octo/../evil/widget")]
    [InlineData("https://github.com/oct%6F/widget")]
    [InlineData("https://github.com./octo/widget")]
    [InlineData("https://github.com:evil/octo/widget")]
    [InlineData("https://[::1]/octo/widget")]
    [InlineData("https://github.com/octo/widget?x=1")]
    [InlineData("https://github.com/octo/wid get")]
    [InlineData("ssh://github.com/octo/x@[evil.example]/")]
    [InlineData("git@github.com:octo/x@[evil.example]:repo")]
    [InlineData("oauth2:SECRETTOKEN@github.com/octo/w")]
    [InlineData("https://github.com/octo/wid:get")]
    [InlineData("ssh://x@[evil.example]@github.com/octo/w")]
    [InlineData("[evil.example]@github.com:octo/w")]
    [InlineData("ssh://git:pw@github.com/octo/w")]
    [InlineData("https://u:p@w@github.com/octo/w")]
    [InlineData("https://user@[evil.example]/octo/w")]
    [InlineData("https://u[x]@github.com/octo/w")]
    [InlineData("https://github.com:[80]/octo/w")]
    [InlineData("https://github.com/octo/w%2e")]
    [InlineData("https://-github.com/octo/w")]
    [InlineData("-ogit@github.com:octo/w")]
    [InlineData("ssh://-ogit@github.com/octo/w")]
    [InlineData("git@-github.com:octo/w")]
    [InlineData("https://github.com:8x/octo/w")]
    [InlineData("https://github.com/octo/\tw")]
    [InlineData("https://user:pa:ss@github.com/octo/w")]
    public void Rejects_everything_else(string url) =>
        Assert.Null(RemoteAddress.Parse(url));

    [Theory]
    [InlineData("https://github.com@evil.example/octo/widget", "evil.example")]
    [InlineData("https://github.com.evil.example/octo/widget", "github.com.evil.example")]
    [InlineData("https://evil.example/github.com/octo/widget", "evil.example")]
    public void Takes_host_from_the_real_authority(string url, string host) =>
        Assert.Equal(host, RemoteAddress.Parse(url)?.Host);
}
