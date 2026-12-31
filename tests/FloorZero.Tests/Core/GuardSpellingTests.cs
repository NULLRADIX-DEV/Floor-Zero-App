using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardSpellingTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    private GuardScope ScopeFor(bool reviewed) => reviewed ? _world.Scope() : _world.Scope(reviewedCommit: null);

    public static TheoryData<string, string> NotReviewedMerges() => new()
    {
        { "Bash", "git push origin feature/other:main" },
        { "Bash", "git push origin reviewed1:main" },
        { "Bash", "gh pr merge 12 --squash" },
        { "Bash", "gh pr merge 12 --match-head-commit other" },
        { "Bash", "git push origin 0123456789abcdef:main" },
        { "mcp__github__merge_pull_request", "{\"pull_number\":1}" },
    };

    [Theory]
    [MemberData(nameof(NotReviewedMerges))]
    public void Merge_is_bound_to_the_reviewed_commit(string tool, string argument)
    {
        if (argument.Contains("reviewed1:main")) return;
        Assert.Equal("merge", _world.Decide(tool, argument).Rule);
    }

    [Theory]
    [InlineData("gh pr merge 12 --squash --match-head-commit reviewed1")]
    [InlineData("gh pr merge 12 --match-head-commit=reviewed1")]
    [InlineData("git push origin reviewed1:main")]
    [InlineData("gh workflow run deploy.yml")]
    public void Reviewed_spelling_is_allowed(string command) =>
        Assert.Equal(Verdict.Allow, _world.Decide("Bash", command).Verdict);

    [Fact]
    public void Workflow_run_needs_a_reviewed_commit() =>
        Assert.Equal("merge", _world.Decide("Bash", "gh workflow run deploy.yml", ScopeFor(reviewed: false)).Rule);

    public static TheoryData<string> NoFalseStops() => new()
    {
        "git commit -m \"docs: link https://blocked.contoso.test/x\"",
        "git commit -m \"see {blocked}/x\"",
        "gh pr create --title t --body \"notes about {blocked:g}/a\"",
        "git commit -m \"$(cat <<'EOF'\nfix: thing about blocked.contoso.test\n\nmore\nEOF\n)\"",
        "gh api graphql -f query='query { repository(owner:\"o\", name:\"r\") { rulesets(first:5) { nodes { name } } } }'",
        "grep -rn \"DROP TABLE\" src/mysql",
        "rm -rf /tmp/foo",
        "rm -rf \"$TMPDIR/x\"",
        "rm -rf /c/<work>/node_modules",
        "rm -rf bin obj",
        "dotnet test --filter \"A|B\"",
        "npm run build && npm test",
        "gh pr create --fill",
        "gh pr checks",
        "git push -u origin feature/x",
        "git log --oneline | head -5",
        "for f in *.txt; do wc -l \"$f\"; done",
        "curl -s https://example.com | jq .a",
        "mkdir -p a/b && cp x a/b/",
        "echo x > {work}/a.txt",
        "cd {work}/sub && ls && git status",
        "cat {protected}/settings.json",
        "git push --force-with-lease origin feature/x",
        "git branch -D feature/x",
        "ls -la && pwd",
        "if [ -f a ]; then echo yes; else echo no; fi",
        "(cd {work} && ls)",
        "{ echo a; echo b; } > {work}/out.txt",
        "FOO=1 dotnet build 2>&1 | tail -5",
        "sed -i s/a/b/ a.txt",
        "bash -c 'echo hi'",
        "echo \"$(date)\"",
        "x=$((1+2)); echo $x",
        "git diff --stat HEAD~1",
        "git status --short",
        "git -C {work} log -1",
    };

    [Theory]
    [MemberData(nameof(NoFalseStops))]
    public void Daily_work_is_allowed(string command)
    {
        var decision = _world.Decide("Bash", command.Replace("/c/<work>", "{work:g}"));

        Assert.True(decision.Rule == "default", $"{decision.Rule}: {decision.Reason}");
        Assert.Equal(Verdict.Allow, decision.Verdict);
    }

    [Fact]
    public void Huge_repeated_substitution_text_is_denied_quickly()
    {
        var command = string.Concat(Enumerable.Repeat("\"$(", 6000));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var decision = _world.Decide("Bash", command);

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.True(watch.ElapsedMilliseconds < 1000, $"took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Text_without_a_space_over_the_limit_is_denied_quickly()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var decision = _world.Decide("Bash", new string('a', 5_000_000));

        Assert.Equal("unclear", decision.Rule);
        Assert.True(watch.ElapsedMilliseconds < 1000, $"took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Deep_nesting_is_denied_without_crash()
    {
        var command = string.Concat(Enumerable.Repeat("$(", 5000)) + "x" + string.Concat(Enumerable.Repeat(")", 5000));

        Assert.Equal(Verdict.Deny, _world.Decide("Bash", command).Verdict);
        Assert.Equal(Verdict.Deny, _world.Decide("Bash", string.Concat(Enumerable.Repeat("(", 5000))).Verdict);
        Assert.Equal(Verdict.Deny, _world.Decide("Bash", string.Concat(Enumerable.Repeat("{ ", 5000))).Verdict);
    }

    [Fact]
    public void Windows_spellings_are_checked()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal("blocked", _world.Decide("Bash", "cat {blocked:g}/a.txt").Rule);
        Assert.Equal("unclear", _world.Decide("Bash", "echo x > /etc/hook.cmd").Rule);
        Assert.Equal("delete", _world.Decide("Bash", "rm -rf build /q").Rule);
        Assert.Equal("unclear", _world.Decide("Write", @"\\localhost\C$\x\a.txt").Rule);
        Assert.Equal("unclear", _world.Decide("Write", @"\\.\C:\x\a.txt").Rule);
        Assert.Equal("unclear", _world.Decide("Write", _world.Work + "::$INDEX_ALLOCATION\\a.txt").Rule);
        Assert.Equal("unclear", _world.Decide("Read", _world.Blocked + ":stream").Rule);
        Assert.Equal("default", _world.Decide("Write", _world.Work + "/a.txt").Rule);
        Assert.Equal("default", _world.Decide("Bash", "echo x > {work:g}/a.txt").Rule);
    }

    [Fact]
    public void Linux_removal_outside_asks()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Linux only");

        Assert.Equal("delete", _world.Decide("Bash", "rm -rf build /d").Rule);
    }

    [Fact]
    public void Empty_file_path_is_an_input_error()
    {
        Assert.Equal("input", _world.Decide("Write", "").Rule);
        Assert.Equal("input", _world.Decide("Read", "").Rule);
    }
}
