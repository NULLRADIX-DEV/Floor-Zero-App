using System.Text;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class ApprovalSummaryTests : IDisposable
{
    private const string Blind = "Der Wächter kann nicht prüfen, was darin passiert. Sie könnte löschen, Geld ausgeben, gesperrte Ordner lesen oder etwas veröffentlichen. Lies den Inhalt, bevor du zustimmst.";
    private const string OwnFile = "Die Datei liegt im Arbeitsordner, Claude kann sie selbst geschrieben haben.";

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Summary_shows_the_script()
    {
        var path = Put(_world.Work, "build.ps1", "Write-Output 'eins'\r\nWrite-Output 'zwei'\r\n");

        var summary = Summary("./build.ps1")!;

        Assert.StartsWith("Claude möchte eine Datei mit Befehlen starten: build.ps1\n", summary);
        Assert.Contains($"Datei: {path}\n", summary);
        Assert.Contains("2 Zeilen\n", summary);
        Assert.DoesNotContain("SHA", summary);
        Assert.EndsWith("Inhalt:\n| Write-Output 'eins'\n| Write-Output 'zwei'", summary);
    }

    [Fact]
    public void One_line_is_counted_as_one_line()
    {
        Put(_world.Work, "build.ps1", "Write-Output 1");

        Assert.Contains("1 Zeile\n", Summary("./build.ps1"));
    }

    [Fact]
    public void Summary_has_its_notes()
    {
        Put(_world.Work, "build.ps1", "Write-Output 1");

        Assert.Contains(Blind, Summary("./build.ps1"));
    }

    [Fact]
    public void Summary_names_a_script_in_the_work_folder()
    {
        Put(_world.Work, "build.ps1", "Write-Output 1");
        Put(_world.Outside, "tool.ps1", "Write-Output 1");

        Assert.Contains(OwnFile, Summary("./build.ps1"));
        Assert.DoesNotContain(OwnFile, Summary("../outside/tool.ps1"));
    }

    [Fact]
    public void Summary_of_a_script_is_redacted()
    {
        var secret = TestSecret.GitHubToken();
        Put(_world.Work, "build.ps1", $"$key = '{secret}'");

        var summary = Summary("./build.ps1")!;

        Assert.DoesNotContain(secret, summary);
        Assert.Contains("Geheimnisse im Inhalt sind ausgeblendet.", summary);
    }

    [Fact]
    public void Long_script_is_cut_in_the_middle()
    {
        Put(_world.Work, "build.ps1", "# start\n" + string.Concat(Enumerable.Repeat("Write-Output 'x'\n", 4000)) + "# end");

        var summary = Summary("./build.ps1")!;

        Assert.Contains("| # start", summary);
        Assert.EndsWith("| # end", summary);
        Assert.Matches(@"\[\.\.\. \d+ Zeichen fehlen \.\.\.\]", summary);
        Assert.InRange(summary.Length, 20_000, 25_000);
    }

    [Fact]
    public void Several_long_scripts_share_the_room()
    {
        foreach (var name in new[] { "a.ps1", "b.ps1", "c.ps1" })
            Put(_world.Work, name, string.Concat(Enumerable.Repeat("Write-Output 'ä'\n", 4000)) + $"# end of {name}");

        var summary = Summary("./a.ps1; ./b.ps1; ./c.ps1")!;

        Assert.Contains("# end of c.ps1", summary);
        Assert.InRange(Encoding.UTF8.GetByteCount(summary), 0, 64 * 1024);
    }

    [Fact]
    public void Characters_that_hide_text_are_shown_as_codes()
    {
        Put(_world.Work, "build.ps1", "Write-Output 1\u001b[2K\rWrite-Output 2\u202e");

        Assert.EndsWith(@"| Write-Output 1\u001B[2K\u000DWrite-Output 2\u202E", Summary("./build.ps1"));
    }

    [Fact]
    public void Program_shows_no_content()
    {
        Put(_world.Work, "tool.exe", "MZ");

        var summary = Summary("./tool.exe")!;

        Assert.EndsWith("Programm, der Inhalt ist nicht lesbar.", summary);
        Assert.Contains(Blind, summary);
    }

    [Fact]
    public void Call_without_files_is_the_call_summary()
    {
        var request = Request("Set-Content a.txt x");

        Assert.Equal(CallSummary.Of(request, "Claude möchte etwas."), ApprovalSummary.Of(request, _world.Scope(), Decisions.Ask("powershell", "Claude möchte etwas.")));
    }

    [Fact]
    public void Command_with_a_secret_has_no_summary() => Assert.Null(Summary($"Set-Content a.txt {TestSecret.GitHubToken()}"));

    [Fact]
    public void Question_for_one_call_says_why_and_nothing_about_counting()
    {
        var decision = GuardPolicy.Decide(Request("pwsh -v"), _world.Scope());

        Assert.Equal("Claude möchte ein Programm nutzen, das eigene Befehle ausführt oder Windows ändert (pwsh).\nDer Wächter kann nicht prüfen, was dabei passiert.", decision.Reason);
    }

    private string Put(string folder, string name, string content)
    {
        Directory.CreateDirectory(folder);
        var path = GuardPath.Normalize(Path.Combine(folder, name));
        File.WriteAllText(path, content);
        return path;
    }

    private ToolRequest Request(string command) => _world.Request("PowerShell", command.Replace('\\', '/'));

    private string? Summary(string command) => ApprovalSummary.Of(Request(command), _world.Scope(), Decisions.Ask("powershell", "Frage"));
}
