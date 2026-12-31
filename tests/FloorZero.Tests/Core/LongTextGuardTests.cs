using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class LongTextGuardTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData(2_000)]
    [InlineData(15_000)]
    public void Word_with_very_many_variables_is_answered(int count)
    {
        var decision = _world.Decide("PowerShell", $"$x = 'a'; iex \"{string.Concat(Enumerable.Repeat("$x", count))}\"");

        Assert.Equal("powershell", decision.Rule);
    }

    [Theory]
    [InlineData("$x", 100_000)]
    [InlineData("$x ", 70_000)]
    public void Text_that_is_too_large_is_denied(string part, int count)
    {
        var decision = _world.Decide("PowerShell", $"$x = 'a'; iex \"{string.Concat(Enumerable.Repeat(part, count))}\"");

        Assert.Equal(Verdict.Deny, decision.Verdict);
    }

    [Fact]
    public void Many_variables_with_many_values_are_answered_in_time()
    {
        var assignments = string.Concat(Enumerable.Range(0, 200).Select(i => $"$x = 'v{i}'; "));
        var words = string.Join(' ', Enumerable.Range(0, 500).Select(i => $"$x$x$x{i}.ps1"));

        var decision = _world.Decide("PowerShell", $"{assignments}iex \"{words}\"");

        Assert.NotEqual("error", decision.Rule);
    }

    [Fact]
    public void Very_many_different_words_are_answered_in_time()
    {
        var words = string.Join(' ', Enumerable.Range(0, 7_000).Select(i => $"w{i}"));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var decision = _world.Decide("PowerShell", $"iex \"{words}\"");

        Assert.Equal("powershell", decision.Rule);
        Assert.True(watch.ElapsedMilliseconds < 4000, $"{watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Path_too_long_to_look_at_is_denied()
    {
        var path = string.Concat(Enumerable.Repeat("./", 600)) + "build.ps1";

        Assert.Equal("unclear", _world.Decide("PowerShell", $"pwsh -File {path}").Rule);
    }
}
