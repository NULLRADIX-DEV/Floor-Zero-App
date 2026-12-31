using FloorZero.PowerShell;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.PowerShell;

public sealed class CommandReaderTests
{
    private static string Line(string text)
    {
        var reading = ScriptText.Read(text);
        Assert.Empty(reading.Unclear);
        return TokenText.Of(reading);
    }

    [Theory]
    [InlineData("Get-Content a.txt", "cat a.txt")]
    [InlineData("GC -Path a.txt, b.txt -TotalCount 3", "cat a.txt b.txt")]
    [InlineData("Get-Content -LiteralPath:a.txt", "cat a.txt")]
    [InlineData("Get-ChildItem -Recurse -Force src", "echo src src/* | ls -R src")]
    [InlineData("Select-String -Pattern x -Path a.txt", "grep -e x a.txt")]
    [InlineData("Set-Content a.txt 'x'", "tee a.txt")]
    [InlineData("Set-Content 'x' -Path a.txt", "tee a.txt")]
    [InlineData("Copy-Item a b -Recurse", "cp -r a b")]
    [InlineData("Copy-Item -LiteralPath a b", "cp a b")]
    [InlineData("Copy-Item a", "cp a .")]
    [InlineData("Move-Item a", "mv a .")]
    [InlineData("Rename-Item x\\a b", "mv x\\a x\\a\\..\\b")]
    [InlineData("New-Item a.txt", "touch a.txt")]
    [InlineData("New-Item -Path d -Name a.txt -ItemType File", "touch d/a.txt")]
    [InlineData("mkdir d", "mkdir d")]
    [InlineData("Set-Location src", "cd src")]
    [InlineData("Out-File a.txt", "tee a.txt")]
    [InlineData("iwr https://example.org -OutFile a.zip", "curl -o a.zip https://example.org")]
    [InlineData("Expand-Archive a.zip d", "unzip -d d a.zip")]
    [InlineData("Resolve-Path a", "echo a a/* | ls a")]
    [InlineData("Join-Path a b", "echo a b")]
    [InlineData("Get-Process", "echo")]
    [InlineData("iwr https://example.org -Method Post -Body x", "curl -X Post -d x https://example.org")]
    [InlineData("iwr https://example.org -InFile a", "curl -T a https://example.org")]
    [InlineData("Out-File -LiteralPath a utf8", "tee a")]
    [InlineData("Join-Path a b -Resolve", "ls a b")]
    [InlineData("Split-Path a -Resolve", "ls a")]
    public void Cmdlet_becomes_the_matching_program(string text, string expected) => Assert.Equal(expected, Line(text));

    [Theory]
    [InlineData("Get-Content -Path '-x'", ".\\-x")]
    [InlineData("Get-Content -LiteralPath '-x\\a'", ".\\-x\\a")]
    public void Path_that_looks_like_an_option_stays_a_path(string text, string expected) =>
        Assert.Contains(expected, TokenText.Of(ScriptText.Read(text)), StringComparison.Ordinal);

    [Theory]
    [InlineData("Get-Content /x/a.txt", "cat \\x\\a.txt")]
    [InlineData("Expand-Archive a.zip /x", "unzip -d \\x a.zip")]
    [InlineData("'x' > /x/a.txt", "echo x > \\x\\a.txt")]
    public void Rooted_cmdlet_path_means_the_current_drive(string text, string expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal(expected, Line(text));
    }

    [Theory]
    [InlineData("ls")]
    [InlineData("gci")]
    [InlineData("dir")]
    [InlineData("Get-ChildItem")]
    public void Alias_and_cmdlet_have_one_kind(string name)
    {
        var reading = ScriptText.Read(name + " x");

        Assert.Equal("echo x x/* | ls x", TokenText.Of(reading));
        Assert.Empty(reading.Kinds);
    }

    public static TheoryData<string, string> Aliases()
    {
        var data = new TheoryData<string, string>();
        foreach (var (alias, name) in CommandAliases.All) data.Add(alias, name);
        return data;
    }

    [Theory]
    [MemberData(nameof(Aliases))]
    public void Every_default_alias_is_known(string alias, string name)
    {
        Assert.Equal(name, CommandAliases.FullName(alias.ToUpperInvariant()));
        Assert.DoesNotContain(alias, ScriptText.Read($"& '{alias}' x").Kinds);
    }

    [Theory]
    [InlineData("foo -x a")]
    [InlineData("alpha $x")]
    public void Command_without_a_kind_is_still_read(string text) => Assert.Equal(text, Line(text));

    [Fact]
    public void All_default_aliases_are_listed() => Assert.Equal(151, CommandAliases.All.Count);

    [Theory]
    [InlineData("curl https://example.org")]
    [InlineData("wget https://example.org")]
    [InlineData("sc a b")]
    [InlineData("cd..")]
    [InlineData("cd\\")]
    [InlineData("cd~")]
    [InlineData("D:")]
    [InlineData("Set-Location -")]
    [InlineData("Set-Location +")]
    public void Name_that_cannot_be_read_is_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("Get-Content a -Nope")]
    [InlineData("Get-Content a -Total 1")]
    [InlineData("Get-Process -ComputerName x")]
    [InlineData("Get-Content -Path")]
    [InlineData("Get-Date 1 2")]
    public void Unknown_parameter_is_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("iex 'x'")]
    [InlineData("Invoke-Expression $x")]
    [InlineData("saps notepad")]
    [InlineData("Start-Job { }")]
    [InlineData("Register-ScheduledTask x")]
    [InlineData("Get-Command x")]
    [InlineData("cmd /c dir")]
    [InlineData("powershell.exe -EncodedCommand AAAA")]
    [InlineData("python script.py")]
    [InlineData("python3.12 script.py")]
    [InlineData("Remove-ItemProperty a b")]
    [InlineData("Clear-RecycleBin")]
    [InlineData("Format-Volume -DriveLetter D")]
    [InlineData("& 'a*b'")]
    [InlineData(".\\timeout.exe 5 git status")]
    [InlineData("cmd --version")]
    [InlineData("bash --version")]
    [InlineData("wmic x")]
    [InlineData("bitsadmin x")]
    [InlineData("Invoke-CimMethod x")]
    [InlineData("ForEach-Object -Begin $m -Process { }")]
    [InlineData("ForEach-Object -Process { } -End 'Delete'")]
    [InlineData(".\\env.exe git status")]
    [InlineData("ForEach-Object Delete")]
    [InlineData("% -MemberName Delete")]
    [InlineData("ForEach-Object $m")]
    [InlineData("ForEach-Object { }, 'Delete'")]
    [InlineData("New-Item -ItemType $t a")]
    [InlineData("New-Item -ItemType SymbolicLink a")]
    [InlineData("New-Item -ItemType Other a")]
    public void Command_that_never_stands_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("Clear-Host")]
    [InlineData("Remove-Variable x")]
    [InlineData("Clear-Content a")]
    [InlineData("Remove-Item a")]
    [InlineData("node --version")]
    [InlineData("ForEach-Object { alpha }")]
    public void Harmless_or_known_deleting_names_are_not_asked_each_time(string text) => Assert.Empty(ScriptText.Read(text).EachTime);

    public static TheoryData<string> BashWords()
    {
        var data = new TheoryData<string>();
        var words = FloorZero.Core.Guarding.ShellParser.ControlWords
            .Concat(FloorZero.Core.Guarding.ForbiddenVariables.Unreadable)
            .Concat(FloorZero.Core.Guarding.ShellExpander.ReservedWords)
            .Concat(["in", "{", "}", "export", "[", "source", ".", "eval", "exec", "command", "builtin", "trap", "alias", "dirs"]);
        foreach (var word in words.Distinct().Where(w => CommandAliases.FullName(w) == w)) data.Add(word);
        return data;
    }

    [Theory]
    [MemberData(nameof(BashWords))]
    public void Every_word_of_the_bash_parser_is_asked_each_time(string word) => Assert.NotEmpty(ScriptText.Read($"& '{word}' x").EachTime);

    [Theory]
    [InlineData("Get-Content HKLM:\\a")]
    [InlineData("Get-ChildItem Env:")]
    [InlineData("Remove-Item Cert:\\a")]
    [InlineData("Set-Location HKCU:")]
    [InlineData("Get-Content Registry::HKEY_USERS")]
    [InlineData("Set-ItemProperty HKCU:\\Software\\X y 1")]
    [InlineData("Set-Content env:PATH x")]
    [InlineData("Invoke-WebRequest https://example.org -OutFile temp:a")]
    [InlineData("Set-ItemProperty -Path:HKCU:\\Software\\X -Name y -Value 1")]
    [InlineData("Set-ItemProperty 'HKLM:\\SOFTWARE\\Windows NT' y 1")]
    [InlineData("Set-Acl Cert: x")]
    [InlineData("Set-ItemProperty 'HKCU://Software/X' y 1")]
    public void Provider_path_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("Stop-Process -Id 1 -Confirm:$false")]
    [InlineData("Write-Warning \"Note: x\"")]
    [InlineData("Write-Error \"Fehler: x\"")]
    [InlineData("Read-Host \"Name:\"")]
    [InlineData("Start-BitsTransfer https://example.org/a.zip a.zip")]
    public void Colon_in_a_text_is_no_provider(string text) => Assert.Empty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("Read-Host")]
    [InlineData("Write-Warning")]
    [InlineData("Write-Error")]
    [InlineData("Write-Verbose")]
    [InlineData("Write-Debug")]
    [InlineData("Write-Information")]
    public void Message_of_one_word_is_no_provider(string cmdlet) => Assert.Empty(ScriptText.Read($"{cmdlet} 'Name:'").EachTime);

    [Theory]
    [InlineData("Start-BitsTransfer http://example.org/a a")]
    [InlineData("Start-BitsTransfer ftp://example.org/a a")]
    public void Web_address_is_no_provider(string text) => Assert.Empty(ScriptText.Read(text).EachTime);

    [Fact]
    public void Command_without_a_kind_still_gets_the_piped_paths()
    {
        var reading = ScriptText.Read("Get-ChildItem x | Set-" + new string('a', 200));

        Assert.NotEmpty(reading.NoKind);
        Assert.EndsWith(" x/*", TokenText.Of(reading), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Get-Service -ov PSDefaultParameterValues")]
    [InlineData("Get-Content a -ov +PSDefaultParameterValues")]
    [InlineData("Get-Content a -ov env:x")]
    [InlineData("Get-Content a -ev $x")]
    [InlineData("Tee-Object -Variable PSDefaultParameterValues")]
    [InlineData("iwr https://example.org -SessionVariable PSDefaultParameterValues")]
    public void Variable_parameter_that_changes_later_commands_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("Get-ChildItem x | Remove-Item", "ls x | rm -r x/*")]
    [InlineData("Get-ChildItem x\\ | Where-Object Name -eq a | Sort-Object | Select-Object -First 1 | Remove-Item", "rm -r x/*")]
    [InlineData("Get-ChildItem | Copy-Item -Destination d", "cp ./* d")]
    [InlineData("Resolve-Path x | Get-Content", "cat x/*")]
    [InlineData("'x' | Remove-Item", "echo x | rm -r x")]
    [InlineData("Get-ChildItem x | Set-Content -Value y", "tee x/*")]
    [InlineData("'x' | Set-Location", "cd x")]
    [InlineData("Get-ChildItem x -Directory | New-Item -Name a", "touch x/*/a")]
    [InlineData("'https://example.org' | Invoke-WebRequest", "curl https://example.org")]
    public void Paths_come_from_the_start_of_the_pipe(string text, string expected) => Assert.Contains(expected, Line(text), StringComparison.Ordinal);

    [Theory]
    [InlineData("$x | Remove-Item")]
    [InlineData("Get-Content list | Remove-Item")]
    [InlineData("Get-ChildItem x | alpha | Remove-Item")]
    [InlineData("Get-ChildItem x | ForEach-Object { $_ } | Remove-Item")]
    [InlineData("Get-ChildItem x -Name | Remove-Item")]
    [InlineData("Get-ChildItem x | Select-Object -ExpandProperty Target | Remove-Item")]
    [InlineData("Get-ChildItem x | Select-Object Name | Remove-Item")]
    [InlineData("Get-ChildItem x | & $y | Remove-Item")]
    public void Unknown_pipe_makes_the_target_dynamic(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.True(reading.Tokens[^2].Dynamic, TokenText.Of(reading));
    }

    [Theory]
    [InlineData("Rename-Item $x b")]
    [InlineData("Rename-Item a $y")]
    [InlineData("New-Item -Path d -Name $n")]
    [InlineData("New-Item -Path $d -Name a")]
    public void Unknown_part_makes_the_new_name_dynamic(string text) => Assert.True(ScriptText.Read(text).Tokens[^2].Dynamic);

    [Theory]
    [InlineData("Remove-Item a")]
    [InlineData("rm a")]
    [InlineData("del -Force a")]
    public void Delete_is_always_recursive(string text) => Assert.Equal("rm -r a", Line(text));

    [Theory]
    [InlineData("New-Item -ItemType Junction -Path x -Target y")]
    [InlineData("New-Item -Type SymbolicLink x -Value y")]
    [InlineData("ni -ItemType HardLink -Path . -Name x -Target y")]
    public void Link_names_its_target(string text) => Assert.StartsWith("ln y ", Line(text), StringComparison.Ordinal);

    [Theory]
    [InlineData("(Set-Location x)")]
    [InlineData("if (1) { Set-Location x }")]
    [InlineData("Get-ChildItem | ForEach-Object { cd x }")]
    [InlineData("$a = cd x")]
    public void Set_location_inside_a_block_is_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("alpha 'a\"b'")]
    [InlineData("alpha ''")]
    [InlineData("alpha 'a b\\'")]
    [InlineData("git log \u2013-oneline")]
    [InlineData("git log \u2013x")]
    [InlineData("git log \u2014x")]
    [InlineData("git log \u2015x")]
    public void Quote_in_an_argument_of_a_program_is_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("Get-Content a -TotalCount (alpha one)")]
    [InlineData("Get-ChildItem -Force:(alpha one)")]
    [InlineData("Get-ChildItem -Depth (alpha one)")]
    [InlineData("New-Item a -ItemType $(alpha one)")]
    [InlineData("Where-Object { alpha one }")]
    [InlineData("Select-Object @{ n = 'x'; e = { alpha one } }")]
    [InlineData("Get-Content a -Nope (alpha one)")]
    [InlineData("iex (alpha one)")]
    public void Commands_inside_a_dropped_value_are_kept(string text) => Assert.Contains("alpha one", TokenText.Of(ScriptText.Read(text)), StringComparison.Ordinal);
}
