using FloorZero.PowerShell;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.PowerShell;

public sealed class ScriptTextTests
{
    private static string Line(string text)
    {
        var reading = ScriptText.Read(text);
        Assert.Empty(reading.Unclear);
        return TokenText.Of(reading);
    }

    [Theory]
    [InlineData("& 'alpha' \"`gamma\" de`lta 'd e'", "alpha gamma delta 'd e'")]
    [InlineData("alpha one; beta && gamma || delta | epsilon", "alpha one ; beta && gamma || delta | epsilon")]
    [InlineData("alpha -x --long=1 -y:2 3kb", "alpha -x --long=1 -y:2 3kb")]
    public void Quotes_and_backticks_become_plain_words(string text, string expected) => Assert.Equal(expected, Line(text));

    [Theory]
    [InlineData("alpha main,feature")]
    [InlineData("alpha @('main', 'feature')")]
    public void Array_becomes_several_words(string text) => Assert.Equal("alpha main feature", Line(text));

    [Fact]
    public void Known_variables_are_resolved()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var temp = Path.GetTempPath().TrimEnd('\\', '/');

        var reading = ScriptText.Read("alpha $HOME $env:USERPROFILE \"$env:TEMP/a\" $env:TMP");

        Assert.Equal(["alpha", home, home, temp + "/a", temp], reading.Tokens.Take(5).Select(t => t.Text));
        Assert.DoesNotContain(reading.Tokens, t => t.Dynamic);
    }

    [Theory]
    [InlineData("alpha $File", "$file")]
    [InlineData("alpha \"$File\\a\"", "$file\\a")]
    [InlineData("alpha $PWD\\a", "$PWD\\a")]
    [InlineData("alpha $env:OTHER", "$OTHER")]
    [InlineData("alpha $env:TMPDIR", "$TMPDIR")]
    [InlineData("alpha $env:HOME", "$HOME")]
    [InlineData("alpha $_", "$_")]
    public void Unknown_variable_is_dynamic(string text, string word)
    {
        var token = ScriptText.Read(text).Tokens[1];

        Assert.Equal(word, token.Text);
        Assert.True(token.Dynamic);
    }

    [Theory]
    [InlineData("alpha ('..\\blo' + 'cked')")]
    [InlineData("alpha ('..\\' + 'blo' + 'cked')")]
    public void Joined_constant_texts_are_one_word(string text) => Assert.Equal("alpha ..\\blocked", Line(text));

    [Theory]
    [InlineData("alpha { beta one }")]
    [InlineData("alpha $(beta one)")]
    [InlineData("alpha (beta one)")]
    [InlineData("alpha @{ k = beta one }")]
    [InlineData("alpha @{ (beta one) = 1 }")]
    [InlineData("alpha \"x $(beta one)\"")]
    [InlineData("alpha 'abc'.Replace((beta one), 'b')")]
    public void Script_block_is_read_inside(string text) => Assert.Contains("$(beta one", Line(text), StringComparison.Ordinal);

    [Theory]
    [InlineData("if (beta) { gamma }")]
    [InlineData("if (1) { } elseif (beta) { } else { gamma }")]
    [InlineData("foreach ($x in beta) { gamma }")]
    [InlineData("for ($i = 0; beta; $i++) { gamma }")]
    [InlineData("while (beta) { gamma }")]
    [InlineData("do { gamma } until (beta)")]
    [InlineData("try { beta } catch { gamma } finally { }")]
    [InlineData("try { } catch { beta } finally { gamma }")]
    [InlineData("$x = if (beta) { gamma }")]
    [InlineData("return $(beta; gamma)")]
    public void If_foreach_while_and_try_are_read_inside(string text)
    {
        var line = Line(text);

        Assert.Contains("beta", line, StringComparison.Ordinal);
        Assert.Contains("gamma", line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("$Name = 'x'", "name=x")]
    [InlineData("$script:Name = 'x'", "name=x")]
    [InlineData("[string]$Name = 'x'", "name=x")]
    [InlineData("$Name = 'x', 'y'", "name=x ; name=y")]
    [InlineData("$Name = beta one", "$(beta one)")]
    public void Assignment_keeps_its_value(string text, string expected) => Assert.Equal(expected, Line(text));

    [Fact]
    public void Environment_assignment_is_upper_case() => Assert.Equal("FOO_BAR=x", Line("$env:Foo_Bar = 'x'"));

    [Theory]
    [InlineData("${c:\\a.txt} = 'x'")]
    [InlineData("alpha ${c:\\a.txt}")]
    [InlineData("$function:x = { }")]
    [InlineData("alpha $alias:x")]
    public void Drive_variable_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("$PSDefaultParameterValues = @{ }")]
    [InlineData("$global:PSDefaultParameterValues = @{ }")]
    [InlineData("foreach ($PSModuleAutoLoadingPreference in 1) { }")]
    [InlineData("$env:PSModulePath = 'x'")]
    [InlineData("$env:PathExt += 'x'")]
    [InlineData("$ExecutionContext = 1")]
    [InlineData("$env:UserProfile = 'x'")]
    [InlineData("$pwd = 'x'")]
    [InlineData("$PWD = 'x'")]
    [InlineData("$home = 'x'")]
    [InlineData("foreach ($home in 'x') { }")]
    public void Variable_that_changes_later_commands_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("function f { }")]
    [InlineData("class C { }")]
    [InlineData("switch (1) { default { } }")]
    [InlineData("trap { continue }")]
    [InlineData("if (1) { trap { continue } }")]
    [InlineData("data { 'x' }")]
    [InlineData("$a.Delete()")]
    [InlineData("$a.Replace('b', 'c')")]
    [InlineData("(alpha).Replace('b', 'c')")]
    [InlineData("[IO.File]::Delete('a')")]
    [InlineData("[Other.Type]::Value")]
    [InlineData("[Other.Type]'x'")]
    [InlineData("[Other.Type]$x = 1")]
    [InlineData("$a.b = 1")]
    [InlineData("$a[0] = 1")]
    [InlineData("alpha @p")]
    [InlineData(". .\\x.ps1")]
    [InlineData("& $x")]
    [InlineData("& \"$x\"")]
    [InlineData("& { alpha }")]
    [InlineData("alpha &")]
    [InlineData("alpha && beta &")]
    [InlineData("alpha --% x")]
    public void Unknown_node_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("trap { beta one }")]
    [InlineData("$a.b = beta one")]
    [InlineData("$a[(beta one)] = 1")]
    [InlineData("& $x (beta one)")]
    [InlineData("& { beta one }")]
    [InlineData(". .\\x.ps1 (beta one)")]
    [InlineData("[Other.Type]::Run((beta one))")]
    [InlineData("$a.$(beta one)")]
    [InlineData("$a.$(beta one)()")]
    public void Commands_in_an_unknown_node_are_read(string text) => Assert.Contains("beta one", TokenText.Of(ScriptText.Read(text)), StringComparison.Ordinal);

    [Theory]
    [InlineData("'x'.Trim().Split(',')")]
    [InlineData("'x'.Replace('a', 'b')")]
    [InlineData("$a.ToString()")]
    [InlineData("[math]::Round(1.5)")]
    [InlineData("[datetime]::Now.AddDays(1)")]
    [InlineData("[string]::Join(',', $a)")]
    [InlineData("$a.Count; $a[0]; -not $a; $a -eq 1; $true ? 1 : 2; @{ a = 1 }; [pscustomobject]@{ }")]
    public void Harmless_methods_are_read(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.Empty(reading.EachTime);
        Assert.Empty(reading.Unclear);
    }

    [Theory]
    [InlineData("(Get-Item a.txt).Attributes++")]
    [InlineData("$env:PATHEXT++")]
    [InlineData("--$PSModuleAutoLoadingPreference")]
    [InlineData("[IO.Path]::GetTempFileName()")]
    [InlineData("[System.IO.Path]::GetTempFileName()")]
    [InlineData("Stop-Computer")]
    [InlineData("Restart-Computer -Force")]
    public void Change_in_passing_is_asked_each_time(string text) => Assert.NotEmpty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("[Environment]::NewLine")]
    [InlineData("[void](New-Item a)")]
    [InlineData("[System.Math]::Round(1.5)")]
    [InlineData("[System.String]::Join(',', $a)")]
    [InlineData("[System.DateTime]::Now")]
    [InlineData("$i = 0; $i++; --$i")]
    public void Everyday_types_are_read(string text) => Assert.Empty(ScriptText.Read(text).EachTime);

    [Theory]
    [InlineData("if (1) { if (1) { if (1) { if (1) { if (1) { alpha } } } } }")]
    [InlineData("alpha { alpha { alpha { alpha { alpha { } } } } }")]
    [InlineData("$a = $b = $c = $d = $e = $f = beta")]
    public void Too_deep_blocks_are_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("alpha (")]
    [InlineData("alpha 'x")]
    [InlineData("param($a) alpha")]
    [InlineData("begin { } process { alpha }")]
    [InlineData("alpha \"`u{41}\"")]
    [InlineData("alpha \"`e\"")]
    [InlineData("alpha \"a`a\"")]
    [InlineData("alpha \"a`0b\"")]
    [InlineData("'x' > a,b")]
    [InlineData("alpha -y:a,b")]
    [InlineData("alpha \"`$a $x\"")]
    public void Syntax_error_is_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Fact]
    public void Too_long_or_too_many_words_are_unclear()
    {
        Assert.NotEmpty(ScriptText.Read("alpha " + new string('a', 64 * 1024)).Unclear);
        Assert.NotEmpty(ScriptText.Read("alpha " + string.Join(' ', Enumerable.Repeat("a", 2001))).Unclear);
        Assert.NotEmpty(ScriptText.Read("alpha { beta " + string.Join(' ', Enumerable.Repeat("a", 2001)) + " }").Unclear);
    }

    [Theory]
    [InlineData("'x' > out.txt", "echo x > out.txt")]
    [InlineData("'x' >> out.txt", "echo x > out.txt")]
    [InlineData("alpha 2> out.txt", "alpha > out.txt")]
    [InlineData("$a = 'x' > out.txt", "$(echo x > out.txt)")]
    public void Output_to_a_file_is_a_kind(string text, string expected)
    {
        var reading = ScriptText.Read(text);

        Assert.Contains("out-file", reading.Kinds);
        Assert.Equal(expected, TokenText.Of(reading));
    }

    [Theory]
    [InlineData("Write-Host \"`n=== $name ===\"")]
    [InlineData("alpha \"`t$x`t$(beta)\"")]
    [InlineData("Write-Host \"a`\"b $x\"")]
    public void Backtick_beside_a_variable_is_read(string text) => Assert.Empty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("alpha \"`$a $b\"")]
    [InlineData("alpha \"$x $(beta `-y)\"")]
    public void Backtick_that_hides_where_a_variable_stands_is_unclear(string text) => Assert.NotEmpty(ScriptText.Read(text).Unclear);

    [Theory]
    [InlineData("alpha > $null")]
    [InlineData("alpha 2>&1")]
    public void Output_to_null_is_no_kind(string text) => Assert.DoesNotContain("out-file", ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("using module Foo")]
    [InlineData("using assembly foo.dll")]
    [InlineData("using namespace System")]
    [InlineData("  USING namespace System")]
    [InlineData("alpha; using namespace System")]
    [InlineData("<# c #> using namespace System")]
    [InlineData("us`ing namespace System")]
    [InlineData("using `\n namespace System")]
    [InlineData("configuration X { }")]
    [InlineData("if (1) { configuration X { } }")]
    [InlineData("Import-DscResource -Name x")]
    [InlineData("#requires -Modules Foo")]
    [InlineData("alpha # Requires")]
    [InlineData("using type x = y")]
    [InlineData("using command a = b")]
    [InlineData("using\nmodule Foo")]
    [InlineData("using <# c #> module Foo")]
    [InlineData("using# c\nmodule Foo")]
    [InlineData("configuration = 1")]
    [InlineData("@{ Configuration = 'Release' }")]
    public void Loading_words_are_refused_before_reading(string text) => Assert.True(LoadingWords.Has(text));

    [Fact]
    public void Hint_for_loading_words_tells_to_quote_a_name_in_a_table() =>
        Assert.Contains("Anführungszeichen", Assert.Single(ScriptText.Read("@{ Configuration = 'Release' }").Unclear), StringComparison.Ordinal);

    [Theory]
    [InlineData("alpha commit -m 'using x'")]
    [InlineData("alpha build --configuration Release")]
    [InlineData("alpha build -configuration Release")]
    [InlineData("alpha $using:x $configuration")]
    [InlineData("Get-Content using.txt")]
    [InlineData("Get-Content .\\configuration\\a")]
    [InlineData("alpha a,using")]
    [InlineData("using:x")]
    [InlineData("alpha publish /p:Configuration=Release")]
    [InlineData("alpha build -p:Configuration=Release")]
    [InlineData("alpha commit -m 'feat: using spans'")]
    [InlineData("alpha commit -m 'fix parser (using spans)'")]
    [InlineData("Select-String '^using' -Path a.cs")]
    [InlineData("alpha '(using|global)' src")]
    [InlineData("Set-Content a.cs @'\nusing System;\n'@")]
    public void Loading_words_in_a_message_pass(string text) => Assert.False(LoadingWords.Has(text));
}
