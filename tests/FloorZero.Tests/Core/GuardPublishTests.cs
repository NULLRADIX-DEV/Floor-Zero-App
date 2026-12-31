using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardPublishTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("mcp__cliphub__upload_clip", "")]
    [InlineData("Bash", "clip-kit publish")]
    public void Nothing_is_named_in_the_code(string tool, string argument) =>
        Assert.Equal(Verdict.Allow, _world.Decide(tool, argument, Unnamed).Verdict);

    [Fact]
    public void Own_program_name_stays() => Assert.Equal("clips", _world.Decide("Bash", "clips upload a.mp4", Unnamed).Rule);

    [Theory]
    [InlineData("mcp__CLIPHUB__Upload_clip", "")]
    [InlineData("Bash", "Clip-Kit PUBLISH")]
    [InlineData("Bash", "python CLIPKIT.py upload x")]
    public void Listed_names_count_in_any_letter_case(string tool, string argument) =>
        Assert.Equal("clips", _world.Decide(tool, argument).Rule);

    [Fact]
    public void Blank_entry_stops_nothing() => Assert.Equal(
        Verdict.Allow,
        _world.Decide("mcp__acme__upload", "", Unnamed with { PublishServers = ["", "  "], PublishPrograms = [""] }).Verdict);

    private GuardScope Unnamed => _world.Scope() with { PublishServers = [], PublishPrograms = [] };
}
