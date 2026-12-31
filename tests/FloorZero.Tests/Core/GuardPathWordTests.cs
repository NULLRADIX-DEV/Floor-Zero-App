using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardPathWordTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Path_with_a_blank_in_a_protected_folder_is_found()
    {
        var spaced = Path.Combine(_world.Root, "my guard");
        var scope = new GuardScope(_world.Work, [_world.Extra], [_world.Blocked], [], [spaced], false, "r");
        var command = "npx prettier --write \"" + spaced.Replace('\\', '/') + "/settings.json\"";

        Assert.Equal("guard", _world.Decide("Bash", command, scope).Rule);
        Assert.Equal("guard", _world.Decide("Bash", "cd \"" + spaced.Replace('\\', '/') + "\" && npx prettier --write settings.json", scope).Rule);
    }

    [Fact]
    public void Relative_cd_in_a_loop_names_the_subshell()
    {
        GuardAssert.Hint(_world, "for p in a b; do cd ..; done", "( cd x && ... )");
    }

    [Fact]
    public void Xargs_sed_names_find_exec()
    {
        GuardAssert.Hint(_world, "grep -rl foo src | xargs sed -i s/a/b/", "find src -exec sed -i");
    }

    [Fact]
    public void Stop_that_only_comes_from_the_older_folder_mentions_and_and()
    {
        var decision = _world.Decide("Bash", "cd src\nrm -rf ../x");

        Assert.NotEqual(Verdict.Allow, decision.Verdict);
        Assert.Contains("&&", decision.Reason, StringComparison.Ordinal);
    }
}
