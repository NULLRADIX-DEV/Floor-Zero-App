using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardShellSubsetTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string, string> Forms() => new()
    {
        { "curl https://" + new string('a', 300) + "@blocked.contoso.test/x", "blocked" },
        { "curl https://" + new string('a', 400) + ".blocked.contoso.test/x", "unclear" },
        { "git clone " + new string('a', 300) + "@blocked.contoso.test:r.git", "blocked" },
    };

    [Theory]
    [MemberData(nameof(Forms))]
    public void Form_is_handled(string command, string rule)
    {
        var decision = _world.Decide("Bash", command);

        Assert.True(decision.Rule == rule, $"{command}: {decision.Rule}: {decision.Reason}");
    }
}
