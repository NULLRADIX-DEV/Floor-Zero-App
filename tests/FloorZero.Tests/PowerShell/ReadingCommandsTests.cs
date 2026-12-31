using FloorZero.PowerShell;

namespace FloorZero.Tests.PowerShell;

public sealed class ReadingCommandsTests
{
    [Theory]
    [InlineData("Get-ChildItem x")]
    [InlineData("Get-Content x")]
    [InlineData("Get-Item x")]
    [InlineData("Get-ItemProperty x")]
    [InlineData("Test-Path x")]
    [InlineData("Resolve-Path x")]
    [InlineData("Convert-Path x")]
    [InlineData("Split-Path x")]
    [InlineData("Join-Path x y")]
    [InlineData("Select-String x y")]
    [InlineData("Get-FileHash x")]
    [InlineData("Import-Csv x")]
    [InlineData("ConvertFrom-Csv x")]
    [InlineData("ConvertFrom-Json x")]
    [InlineData("ConvertTo-Json x")]
    [InlineData("Compare-Object x y")]
    [InlineData("Get-Location")]
    [InlineData("Set-Location x")]
    [InlineData("Get-Date")]
    [InlineData("Get-Process")]
    [InlineData("Where-Object x")]
    [InlineData("Select-Object x")]
    [InlineData("Sort-Object x")]
    [InlineData("Group-Object x")]
    [InlineData("Measure-Object x")]
    [InlineData("Format-Table x")]
    [InlineData("Format-List x")]
    [InlineData("Out-String")]
    [InlineData("Out-Null")]
    [InlineData("Write-Output x")]
    [InlineData("Write-Host x")]
    [InlineData("git status")]
    [InlineData("git log --oneline")]
    [InlineData("git diff HEAD~1")]
    [InlineData("git show HEAD")]
    [InlineData("git ls-files")]
    [InlineData("git ls-tree HEAD")]
    [InlineData("git rev-parse HEAD")]
    [InlineData("git rev-list HEAD")]
    [InlineData("git blame a")]
    [InlineData("git describe")]
    [InlineData("git shortlog")]
    [InlineData("git merge-base a b")]
    [InlineData("git.exe status")]
    [InlineData("1 + 1; $PSVersionTable; $x = 5")]
    public void Reading_commands_need_no_kind(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.Empty(reading.Kinds);
        Assert.Empty(reading.EachTime);
        Assert.Empty(reading.Unclear);
    }

    [Theory]
    [InlineData("git log --output=x", "git log")]
    [InlineData("git diff --outp=x", "git diff")]
    [InlineData("git diff --output x", "git diff")]
    [InlineData("git diff --ext-diff", "git diff")]
    [InlineData("git log -p --textconv", "git log")]
    [InlineData("git log --show-signature", "git log")]
    [InlineData("git log --format=%G?", "git log")]
    [InlineData("git log '--out=x'", "git log")]
    [InlineData("git log $x", "git log")]
    [InlineData("git diff \"$x\"", "git diff")]
    [InlineData("git --git-dir=x status", "git status")]
    [InlineData("git --work-tree x status", "git status")]
    [InlineData("git --exec-path=x status", "git status")]
    public void Git_option_that_writes_or_starts_a_program_needs_a_kind(string text, string kind) => Assert.Equal([kind], ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("get-content.exe x")]
    [InlineData("git branch")]
    [InlineData("git fetch")]
    [InlineData("gh pr view 1")]
    [InlineData("Tee-Object a")]
    [InlineData("ForEach-Object { }")]
    [InlineData("Get-Service")]
    [InlineData("Get-Help x")]
    public void Command_that_is_not_on_the_list_needs_a_kind(string text) => Assert.NotEmpty(ScriptText.Read(text).Kinds);
}
