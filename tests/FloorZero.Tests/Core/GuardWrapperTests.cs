using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardWrapperTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("cmd")]
    [InlineData("script")]
    public void Mcp_shell_fields_are_read_as_shell(string field) =>
        GuardAssert.Rule(_world, "mcp__shell__run", "{\"" + field + "\":\"git push -f origin main\"}", "delete");
}
