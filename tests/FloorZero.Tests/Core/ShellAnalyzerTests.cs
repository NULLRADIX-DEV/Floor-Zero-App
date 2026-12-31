using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Core;

public sealed class ShellAnalyzerTests
{
    private static ShellFindings Analyze(string command, string? folder = null)
    {
        var findings = new ShellFindings();
        ShellAnalyzer.Run(command, folder, remote: false, depth: 0, findings);
        return findings;
    }

    private static string[] Render(string command) =>
        Analyze(command, Path.GetTempPath()).Calls.Where(c => c.Name.Length > 0)
            .Select(c => string.Join('|', c.Arguments.Select(a => a.Text).Prepend(c.Name))).ToArray();

    private static IReadOnlyList<string> Unclear(string command) => Analyze(command, Path.GetTempPath()).Unclear;

    [Theory]
    [InlineData("git status", "git|status")]
    [InlineData("a && b || c; d | e & f", "a", "b", "c", "d", "e", "f")]
    [InlineData("one\ntwo", "one", "two")]
    [InlineData("echo 'a && b' \"c ; d\"", "echo|a && b|c ; d")]
    [InlineData("echo \"a \\\"b\\\"\"", "echo|a \"b\"")]
    [InlineData("git status # comment", "git|status")]
    [InlineData("echo a#b", "echo|a#b")]
    [InlineData("FOO=1 BAR=2 dotnet build", "dotnet|build")]
    [InlineData("/usr/bin/Git.EXE status", "git|status")]
    [InlineData("\"C:\\Program Files\\Git\\bin\\git.exe\" log", "git|log")]
    [InlineData("a\\\nb", "ab")]
    [InlineData("(cd x && ls)", "cd|x", "ls")]
    [InlineData("echo $(git status)", "git|status", "echo|$(...)")]
    [InlineData("echo \"$(git status)\"", "git|status", "echo|$(...)")]
    [InlineData("if true; then rm x; else rm y; fi", "true", "rm|x", "rm|y")]
    [InlineData("for f in *.txt; do wc -l \"$f\"; done", "wc|-l|$f")]
    [InlineData("{ echo a; echo b; } > out.txt", "echo|a", "echo|b")]
    [InlineData("bash -c \"git status\"", "git|status")]
    [InlineData("sh -lc 'git status'", "git|status")]
    [InlineData("env FOO=1 git status", "git|status")]
    [InlineData("sudo -u root git status", "git|status")]
    [InlineData("nohup timeout 5 git status", "git|status")]
    [InlineData("rtk proxy git status", "git|status")]
    [InlineData("npx --yes tsc --noEmit", "tsc|--noEmit")]
    [InlineData("pnpm dlx prettier --check .", "prettier|--check|.")]
    [InlineData("xargs -I{} ls {}", "ls|{}")]
    [InlineData("ssh -p 22 host 'ls /srv'", "ssh|-p|22|host|ls /srv", "ls|/srv")]
    [InlineData("find . -name x -exec ls {} +", "find|.|-name|x|-exec|ls|{}|+", "ls|.")]
    [InlineData("echo x 2>&1 >/dev/null", "echo|x")]
    public void Splits_into_calls(string command, params string[] expected)
    {
        Assert.Equal(expected, Render(command));
        Assert.Empty(Unclear(command));
    }

    [Theory]
    [InlineData("cmd /c git push -f origin main")]
    [InlineData("cmd.exe /d /s /c \"git push -f origin main\"")]
    [InlineData("powershell -NoProfile -Command \"git push -f origin main\"")]
    [InlineData("pwsh -c 'git status'")]
    [InlineData("echo `git status`")]
    [InlineData("echo \"`git status`\"")]
    [InlineData("echo $'\\x67it'")]
    [InlineData("echo $\"x\"")]
    [InlineData("eval git status")]
    [InlineData("wsl git status")]
    [InlineData("f() { git status; }")]
    [InlineData("function f { git status; }")]
    [InlineData("echo x | bash")]
    [InlineData("bash <<'EOF'\ngit status\nEOF")]
    [InlineData("bash <<< 'git status'")]
    [InlineData("bash -s")]
    [InlineData("bash -c \"$CMD\"")]
    [InlineData("bash --weird -c 'x'")]
    [InlineData("cat <<EOF\nx\nEOF")]
    [InlineData("cat <<'EOF'\nx")]
    [InlineData("cd")]
    [InlineData("cd -")]
    [InlineData("cd \"$DIR\"")]
    [InlineData("pushd x")]
    [InlineData("popd")]
    [InlineData("PATH=/x git status")]
    [InlineData("GIT_DIR=/x git status")]
    [InlineData("BASH_ENV=/x ls")]
    [InlineData("env -S 'git status'")]
    [InlineData("sudo --weird git status")]
    [InlineData("$CMD status")]
    [InlineData("echo ${x:-$(date)}")]
    [InlineData("diff <(ls) <(ls)")]
    [InlineData("echo \"abc")]
    [InlineData("echo $(date")]
    [InlineData("echo a\u0001b")]
    public void Unreadable_text_is_unclear(string command) => Assert.NotEmpty(Unclear(command));

    [Fact]
    public void Heredoc_inside_substitution_is_data()
    {
        const string command = "git commit -m \"$(cat <<'EOF'\nfix: git push -f origin main\n\nmore\nEOF\n)\"";

        Assert.Empty(Unclear(command));
        Assert.Equal(["cat", "git|commit|-m|$(...)"], Render(command));
    }

    [Fact]
    public void Folders_follow_cd_as_a_set_of_possibilities()
    {
        string?[] Folders(string command) => Analyze(command, Path.GetTempPath()).Calls
            .Where(c => c.Name == "marker").Select(c => c.Folder).ToArray();
        var root = Path.GetTempPath();

        Assert.Equal([Path.GetFullPath("sub", root)], Folders("cd sub && marker"));
        Assert.Equal([root], Folders("(cd sub && ls); marker"));
        Assert.Equal([root, Path.GetFullPath("sub", root)], Folders("cd sub | cat; marker"));
        Assert.Equal([root, Path.GetFullPath("sub", root)], Folders("true || cd sub; marker"));
        Assert.Equal([root, Path.GetFullPath("sub", root)], Folders("cd sub\nmarker"));
        Assert.Equal([root], Folders("for f in a; do cd sub; done; marker"));
        var absolute = Path.Combine(root, "abs").Replace('\\', '/');
        Assert.Equal([root, Path.GetFullPath(absolute)], Folders($"for f in a; do cd {absolute}; done; marker"));
        Assert.Equal([Path.GetFullPath("sub/deep", root)], Folders("cd sub && cd deep && marker"));
    }

    [Fact]
    public void Limits_make_text_unclear_without_crashing()
    {
        Assert.NotEmpty(Unclear(new string('a', 70_000)));
        Assert.NotEmpty(Unclear(string.Join(' ', Enumerable.Repeat("a", 2001))));
        Assert.NotEmpty(Unclear(string.Concat(Enumerable.Repeat("$(", 6)) + "x" + string.Concat(Enumerable.Repeat(")", 6))));
        Assert.NotEmpty(Unclear(string.Concat(Enumerable.Repeat("(", 6)) + "x" + string.Concat(Enumerable.Repeat(")", 6))));
        var nested = "echo x";
        for (var i = 0; i < 6; i++) nested = $"bash -c '{nested.Replace("'", "'\\''")}'";
        Assert.NotEmpty(Unclear(nested));
    }
}
