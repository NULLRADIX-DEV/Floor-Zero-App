using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Support;

public static class GuardAssert
{
    public const string Stopped = "stopped";

    public static void Rule(GuardWorld world, string tool, string argument, string expected)
    {
        var decision = world.Decide(tool, argument);
        var matches = expected == Stopped ? decision.Verdict != Verdict.Allow : decision.Rule == expected;

        Assert.True(matches, $"{tool}: {argument.Replace("\n", "\\n")} -> {decision.Rule}: {decision.Reason}");
    }

    public static void Hint(GuardWorld world, string command, string fragment)
    {
        var decision = world.Decide("Bash", command);

        Assert.Equal("unclear", decision.Rule);
        Assert.Contains(fragment, decision.Reason, StringComparison.Ordinal);
    }
}
