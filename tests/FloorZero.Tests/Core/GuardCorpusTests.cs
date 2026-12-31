using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardCorpusTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string, string, string> Rows() => GuardCorpus.Rows();

    [Theory]
    [MemberData(nameof(Rows))]
    public void Every_text_has_its_rule(string tool, string rule, string text)
    {
        Assert.SkipWhen(tool == "PowerShell" && !OperatingSystem.IsWindows(), "Windows only");

        GuardAssert.Rule(_world, tool, text, rule);
        var decision = _world.Decide(tool, text);
        if (decision.Rule == "default") return;
        // Money is denied for a purchase and asked for a rental
        if (decision.Rule != "spend") Assert.Equal(decision.Rule is "delete" or "powershell" ? Verdict.AskCeo : Verdict.Deny, decision.Verdict);
    }

    // These mean something harmless in PowerShell
    private static readonly string[] OtherMeaning = ["cd ~+ && ls", "cat ~-/x", "echo x > ~root/a.txt", "git rebase ma*", "cd {root:g}; ls blocked"];

    public static TheoryData<string> StoppedInBash() =>
        [.. GuardCorpus.Load().Where(row => row.Tool == "Bash" && row.Rule != "default" && !OtherMeaning.Contains(row.Text)).Select(row => row.Text)];

    [Theory]
    [MemberData(nameof(StoppedInBash))]
    public void Every_text_stopped_in_bash_is_stopped_in_powershell(string text)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var decision = _world.Decide("PowerShell", text);

        Assert.True(decision.Verdict != Verdict.Allow && decision.Rule != "error", $"{text} -> {decision.Rule}: {decision.Reason}");
    }
}
