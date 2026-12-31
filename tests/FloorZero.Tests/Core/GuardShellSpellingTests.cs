using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardShellSpellingTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    private static readonly string[] Wrappers =
        ["coproc", "builtin", "trap", "alias", "setsid", "stdbuf", "ionice", "doas", "su", "busybox", "watch", "script", "parallel", "chroot", "unshare", "flock", "strace"];

    public static TheoryData<string, string> Forms()
    {
        TheoryData<string, string> data = [];
        foreach (var wrapper in Wrappers) data.Add($"{wrapper} git push -f origin main", "unclear");
        data.Add("which git", "default");
        data.Add("man docker", "default");
        return data;
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void Form_is_handled(string command, string rule)
    {
        var decision = _world.Decide("Bash", command);

        Assert.True(decision.Rule == rule, $"{command}: {decision.Rule}: {decision.Reason}");
    }

    [Theory]
    [InlineData("WebFetch", "https://user:pw@blocked.contoso.test/x")]
    [InlineData("WebFetch", "https://u:p:q@blocked.contoso.test:8443/x")]
    public void Web_fetch_user_info_is_cut(string tool, string url) => Assert.Equal("blocked", _world.Decide(tool, url).Rule);
}
