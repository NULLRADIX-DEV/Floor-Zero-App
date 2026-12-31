using FloorZero.Core.Guarding;
using FloorZero.PowerShell;

namespace FloorZero.Tests.Core;

public sealed class KindSentencesTests
{
    private const string Unknown = "ein Programm starten, von dem der Wächter nicht weiß, was es tut";

    public static TheoryData<string> WritingCmdlets() =>
        new(CmdletTable.All.Where(cmdlet => !cmdlet.Has(Trait.Reads)).Select(cmdlet => cmdlet.Name).Append("out-file").Distinct());

    [Theory]
    [MemberData(nameof(WritingCmdlets))]
    public void Every_writing_cmdlet_says_what_it_does(string kind) => Assert.Contains(kind, KindSentences.Kinds);

    [Theory]
    [InlineData("git add")]
    [InlineData("git commit")]
    [InlineData("git push")]
    [InlineData("git branch")]
    [InlineData("git checkout")]
    [InlineData("git reset")]
    [InlineData("git config")]
    [InlineData("dotnet build")]
    [InlineData("dotnet test")]
    [InlineData("dotnet run")]
    [InlineData("dotnet tool install")]
    [InlineData("npm install")]
    [InlineData("npm run build")]
    [InlineData("pnpm install")]
    [InlineData("docker build")]
    [InlineData("docker run")]
    [InlineData("docker compose up")]
    [InlineData("gh pr create")]
    [InlineData("curl")]
    [InlineData("tar")]
    [InlineData("kubectl apply")]
    [InlineData("stop-process")]
    public void Common_program_says_what_it_does(string kind)
    {
        Assert.NotEmpty(KindSentences.Of(kind));
        Assert.NotEqual(Unknown, KindSentences.Of(kind));
    }

    [Theory]
    [InlineData("acme")]
    [InlineData("acme deploy")]
    [InlineData("git acme")]
    [InlineData("node --version")]
    public void Unknown_program_is_said_to_be_unknown(string kind) => Assert.Equal(Unknown, KindSentences.Of(kind));

    [Fact]
    public void Removing_new_work_says_that_it_is_gone() => Assert.Contains("diese Arbeit ist dann weg", KindSentences.Of("git clean"));

    [Fact]
    public void Heading_takes_the_short_form() => Assert.Equal("Dateien schreiben", KindSentences.Short("set-content"));

    [Fact]
    public void Every_cmdlet_without_a_sentence_of_its_own_gets_the_line_for_unknown_programs()
    {
        var without = CommandAliases.All.Values.Distinct().Where(name => !KindSentences.Kinds.Contains(name)).ToList();

        Assert.NotEmpty(without);
        Assert.All(without, name => Assert.Equal(Unknown, KindSentences.Of(name)));
    }

    [Fact]
    public void Sentences_are_short_and_fit_into_a_line() =>
        Assert.All(KindSentences.Kinds, kind => Assert.Matches(@"^[^\n|]{5,130}[^.\n|]$", KindSentences.Of(kind)));
}
