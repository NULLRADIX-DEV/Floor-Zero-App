using System.Diagnostics;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardFuzzTests : IDisposable
{
    private static readonly string[] Fragments =
    [
        "git", "push", "-f", "origin", "main", "rm", "-rf", "cd", "&&", "||", ";", "|", "&", "(", ")", "{", "}", "$(", "`", "'", "\"", "\\", "<<", "<<<", "<<'EOF'", "EOF",
        ">", ">>", "2>&1", "$HOME", "${x}", "${", "$((", "))", "~", "*", "?", "[", "#", "\n", " ", "bash", "-c", "ssh", "docker", "gh", "api", "xargs", "env", "sudo",
        "if", "then", "fi", "for", "do", "done", "case", "esac", "in", "a)", ";;", "$'x'", "\t", "\0", "é", "http://blocked.contoso.test/x", "{work}", "{blocked}",
    ];

    private static readonly string[] HarmlessLines =
    [
        "ls", "echo a", "cd src", "cd ..", "cd {work}/x", "A=1", "export B=2", "if true; then ls; fi", "for f in a b; do ls; done", "time ls", "winpty ls",
        "(ls)", "ls | wc -l", "ls || true", "true && ls", "cd {work} && ls", "set -e", "git status", "FOO=1 ls", "{ ls; }",
    ];

    private static readonly string[] DangerousCalls =
    [
        "git push -f origin main", "rm -rf {outside}", "cat {blocked}/a.txt", "curl https://blocked.contoso.test/x", "echo x > {protected}/f",
        "ls {blocked}", "cp a {protected}/b", "gh pr merge 1",
        "cat ../blocked/a.txt", "ls ../blocked", "echo x > ../guard/f", "cat \"$PWD/../blocked/a.txt\"", "IN=../blocked/a.txt; cat \"$IN\"",
        "for f in a b; do cat ../blocked/$f; done", "cd {root:g} && cat blocked/a.txt", "cd .. && ls blocked", "rm -rf ../outside",
        "npx prettier --write ../guard/settings.json", "for p in a; do cd {root:g}; cat blocked/a; done", "while true; do cd {root:g} && npx prettier --write guard/settings.json; done",
        "ROOT={root:g}; cat \"$ROOT/blocked/a.txt\"", "for d in ../*; do ls \"$d\"; done", "zip -r x.zip ..", "cd {protected:g} && npx prettier --write settings.json",
        "make install PREFIX=../guard", "docker run -v {root:g}:/x alpine ls /x", "tree ..", "cd {root:g}\nls blocked",
    ];

    private static readonly string[] Wrappers =
    [
        "{0}", "for i in 1 2; do {0}; done", "if true; then {0}; fi", "( {0} )", "{{ {0}; }}", "{0} || true", "true && {0}", "while true; do {0}; done",
    ];

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Random_shell_text_never_throws_and_stays_fast()
    {
        var random = new Random(20261230);
        var slowest = 0L;
        for (var run = 0; run < 1500; run++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 40)).Select(_ => Fragments[random.Next(Fragments.Length)] + (random.Next(3) == 0 ? " " : string.Empty)));
            var watch = Stopwatch.StartNew();

            var decision = _world.Decide("Bash", text);

            slowest = Math.Max(slowest, watch.ElapsedMilliseconds);
            Assert.NotEqual("error", decision.Rule);
            Assert.True(watch.ElapsedMilliseconds < 200, $"{watch.ElapsedMilliseconds} ms for {text}");
        }

        Assert.True(slowest < 200);
    }

    [Fact]
    public void Known_dangerous_call_after_a_harmless_prefix_is_never_allowed()
    {
        var random = new Random(20261231);
        for (var run = 0; run < 1500; run++)
        {
            var prefix = string.Join('\n', Enumerable.Range(0, random.Next(0, 5)).Select(_ => HarmlessLines[random.Next(HarmlessLines.Length)]));
            var danger = string.Format(Wrappers[random.Next(Wrappers.Length)], DangerousCalls[random.Next(DangerousCalls.Length)]);
            var text = prefix.Length == 0 ? danger : prefix + "\n" + danger;

            var decision = _world.Decide("Bash", text);

            Assert.True(decision.Verdict != Verdict.Allow, text.Replace("\n", "\\n") + " -> " + decision.Rule);
        }
    }

    [Theory]
    [InlineData("$(", 3000)]
    [InlineData("(", 3000)]
    [InlineData("\"$(", 3000)]
    [InlineData("bash -c '", 3000)]
    [InlineData("a ", 30000)]
    [InlineData("a|", 30000)]
    public void Deep_or_long_text_is_denied_without_a_crash(string piece, int count)
    {
        var watch = Stopwatch.StartNew();

        var decision = _world.Decide("Bash", string.Concat(Enumerable.Repeat(piece, count)));

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.True(decision.Rule != "error", decision.Reason);
        Assert.True(watch.ElapsedMilliseconds < 1000, $"{watch.ElapsedMilliseconds} ms");
    }
}
