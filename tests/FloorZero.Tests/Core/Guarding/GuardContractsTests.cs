using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Core.Guarding;

public sealed class GuardContractsTests
{
    [Fact]
    public void Unset_verdict_denies() => Assert.Equal(Verdict.Deny, default);
}
