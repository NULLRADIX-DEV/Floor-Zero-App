using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardDailyWorkTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("TodoWrite", "{\"todos\":[{\"content\":\"call http://<host>:<port> and fix\",\"status\":\"pending\"}]}")]
    [InlineData("Agent", "{\"prompt\":\"look at https://blocked.contoso.test/x and report\",\"description\":\"look\"}")]
    public void Free_text_of_other_tools_is_not_checked(string tool, string input) =>
        GuardAssert.Rule(_world, tool, input, "default");

    [Theory]
    [InlineData("[[ -f a ]] && ls", "[ ]")]
    [InlineData("while read x; do ls; done", "for")]
    [InlineData("declare FOO=1", "NAME=wert")]
    [InlineData("read x", "NAME=wert")]
    [InlineData("env | grep X", "printenv X")]
    [InlineData("find . | xargs rm", "-delete")]
    [InlineData("GIT_EDITOR=true git rebase --continue", "git -c core.editor=true rebase --continue")]
    public void Stopped_construct_names_its_way_out(string command, string fragment) => GuardAssert.Hint(_world, command, fragment);
}
