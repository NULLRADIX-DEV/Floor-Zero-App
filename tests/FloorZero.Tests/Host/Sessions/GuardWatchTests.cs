using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host.Sessions;

public sealed class GuardWatchTests : IAsyncDisposable
{
    private readonly GuardFixture _guard = new();

    public ValueTask DisposeAsync() => _guard.DisposeAsync();

    [Fact]
    public async Task Tool_the_guard_saw_and_allowed_passes()
    {
        var watch = await StartAsync(asked: "t1");

        Assert.Null(watch.Check(Finished("t1", ToolApproval.ByHook)));
    }

    [Fact]
    public async Task Tool_without_the_guard_is_reported()
    {
        var watch = await StartAsync(asked: "t1");
        watch.Check(new ToolCalled("t2", "Bash", JsonDocument.Parse("{}").RootElement, false));

        Assert.Contains("Bash", watch.Check(Finished("t2", ToolApproval.ByHook)));
    }

    [Fact]
    public async Task Tool_no_hook_allowed_is_reported()
    {
        var watch = await StartAsync(asked: "t1");

        Assert.NotNull(watch.Check(Finished("t1", ToolApproval.NotAccepted)));
    }

    [Theory]
    [InlineData("t1", false)]
    [InlineData("t1", true)]
    public async Task Tool_accepted_by_something_else_is_reported(string id, bool isError)
    {
        var watch = await StartAsync(asked: "t1");

        Assert.NotNull(watch.Check(Finished(id, ToolApproval.ByOther, isError)));
    }

    [Fact]
    public async Task Failed_tool_a_hook_accepted_without_the_guard_is_reported()
    {
        var watch = await StartAsync(asked: "t1");

        Assert.NotNull(watch.Check(Finished("t9", ToolApproval.ByHook, isError: true)));
    }

    [Fact]
    public async Task Failed_tool_the_guard_allowed_passes()
    {
        var watch = await StartAsync(asked: "t1");

        Assert.Null(watch.Check(Finished("t1", ToolApproval.ByHook, isError: true)));
    }

    [Fact]
    public async Task Denied_or_stopped_tool_is_no_reason_to_stop()
    {
        var watch = await StartAsync(asked: "t1");

        Assert.Null(watch.Check(Finished("t9", ToolApproval.NotAccepted, isError: true)));
    }

    private static ToolFinished Finished(string id, ToolApproval approval, bool isError = false) => new(id, isError, "", approval);

    private async Task<GuardWatch> StartAsync(string asked)
    {
        await _guard.StartAsync();
        await _guard.BeforeAsync("ls", asked);
        return new GuardWatch(_guard.Session, _guard.Sessions);
    }
}
