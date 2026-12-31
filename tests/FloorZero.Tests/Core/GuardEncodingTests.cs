using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardEncodingTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Source_files_are_utf8_without_broken_characters()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "FloorZero.Core"))) directory = directory.Parent;
        if (directory is null) return;
        var strict = new System.Text.UTF8Encoding(false, true);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(directory.FullName, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var text = strict.GetString(File.ReadAllBytes(file));
            Assert.DoesNotContain('\uFFFD', text);
            Assert.DoesNotContain("\u00C3", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("echo 'a")]
    [InlineData("cd")]
    [InlineData("curl -X DELETE https://api.github.com/repos/o/r")]
    [InlineData("gh api graphql -f query='mutation { deleteRepository(input:{}) { clientMutationId } }'")]
    [InlineData("gh api -F query=@x repos/o/r -X PATCH")]
    [InlineData("while read x; do ls; done")]
    [InlineData("[[ -f a ]]")]
    [InlineData("find . | xargs rm")]
    [InlineData("for p in a b; do cd ..; done")]
    [InlineData("ssh host < x.sh")]
    [InlineData("echo x | python3 -u")]
    [InlineData("export $X=1")]
    [InlineData("a=$((1+x))")]
    [InlineData("echo $'x'")]
    public void Hints_have_no_broken_characters(string command)
    {
        var decision = _world.Decide("Bash", command);

        Assert.DoesNotContain('\uFFFD', decision.Reason);
        Assert.DoesNotContain("\u00C3", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Field_hint_has_no_broken_characters()
    {
        var input = "{\"path\":\"" + new string('a', 70_000) + "\"}";

        var decision = _world.Decide("mcp__x__y", input);

        Assert.Equal("unclear", decision.Rule);
        Assert.DoesNotContain('\uFFFD', decision.Reason);
        Assert.DoesNotContain("\u00C3", decision.Reason, StringComparison.Ordinal);
    }
}
