using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardHiddenTargetTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Backslash_at_the_end_is_unclear()
    {
        var request = new ToolRequest("s1", "Bash", JsonSerializer.SerializeToElement(new { command = "echo a\\" }), _world.Work);

        Assert.Equal("unclear", GuardPolicy.Decide(request, _world.Scope()).Rule);
    }

    [Fact]
    public void File_tools_do_not_cut_wildcards() =>
        GuardAssert.Rule(_world, "Write", "{work}/[x]/../../guard/settings.json", "guard");
}
