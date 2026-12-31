using System.Text.Json;
using System.Text.RegularExpressions;
using FloorZero.Core.Activity;
using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Core;

public sealed class ActivityTextTests
{
    private static Activity Tool(string tool, object? input = null) =>
        ActivityText.Of("tool", tool, input is null ? null : JsonSerializer.Serialize(input));

    [Theory]
    [InlineData("Read", """{"file_path":"C:\\work\\shop\\summe.cs"}""", "Will summe.cs lesen", ActivityKind.Searching)]
    [InlineData("NotebookRead", """{"notebook_path":"/work/shop/plot.ipynb"}""", "Will plot.ipynb lesen", ActivityKind.Searching)]
    [InlineData("Write", """{"file_path":"/work/shop/summe.cs","content":"x"}""", "Will summe.cs schreiben", ActivityKind.Writing)]
    [InlineData("Edit", """{"file_path":"summe.cs"}""", "Will summe.cs ändern", ActivityKind.Writing)]
    [InlineData("MultiEdit", """{"file_path":"summe.cs","edits":[]}""", "Will summe.cs ändern", ActivityKind.Writing)]
    [InlineData("NotebookEdit", """{"notebook_path":"plot.ipynb"}""", "Will plot.ipynb ändern", ActivityKind.Writing)]
    [InlineData("Glob", """{"pattern":"**/*.cs"}""", "Will nach „**/*.cs“ suchen", ActivityKind.Searching)]
    [InlineData("Grep", """{"pattern":"Summe"}""", "Will nach „Summe“ suchen", ActivityKind.Searching)]
    [InlineData("ToolSearch", """{"query":"select:Read,Edit"}""", "Sucht ein passendes Werkzeug", ActivityKind.Searching)]
    [InlineData("LS", """{"path":"/work/shop"}""", "Will sich einen Ordner ansehen", ActivityKind.Searching)]
    [InlineData("LSP", """{"operation":"hover"}""", "Will im Code suchen", ActivityKind.Searching)]
    [InlineData("WebSearch", """{"query":"CSV lesen"}""", "Will im Netz nach „CSV lesen“ suchen", ActivityKind.Searching)]
    [InlineData("WebFetch", """{"url":"https://example.org/docs/a?b=1"}""", "Will example.org lesen", ActivityKind.Searching)]
    [InlineData("Bash", """{"command":"dotnet test\necho done"}""", "Will ausführen: dotnet test …", ActivityKind.Running)]
    [InlineData("PowerShell", """{"command":"Get-ChildItem"}""", "Will ausführen: Get-ChildItem", ActivityKind.Running)]
    [InlineData("Agent", """{"description":"Tests prüfen"}""", "Will sich Hilfe holen: Tests prüfen", ActivityKind.Running)]
    [InlineData("Task", """{"description":"Tests prüfen"}""", "Will sich Hilfe holen: Tests prüfen", ActivityKind.Running)]
    [InlineData("TaskCreate", """{"subject":"a"}""", "Ordnet die nächsten Schritte", ActivityKind.Thinking)]
    [InlineData("TodoWrite", """{"todos":[]}""", "Ordnet die nächsten Schritte", ActivityKind.Thinking)]
    [InlineData("TaskStop", "{}", "Will einen laufenden Schritt beenden", ActivityKind.Running)]
    [InlineData("TaskOutput", "{}", "Schaut nach einem laufenden Schritt", ActivityKind.Running)]
    [InlineData("BashOutput", "{}", "Schaut nach einem laufenden Befehl", ActivityKind.Running)]
    [InlineData("KillShell", "{}", "Will einen laufenden Befehl beenden", ActivityKind.Running)]
    [InlineData("ReadMcpResourceTool", "{}", "Will in angebundene Quellen schauen", ActivityKind.Searching)]
    [InlineData("Skill", """{"skill":"review"}""", "Will den Skill review benutzen", ActivityKind.Running)]
    [InlineData("mcp__floorzero__delegate", """{"person":"Kai Nowak","title":"Summe ausgeben","task":"x"}""",
        "Will Kai Nowak einen Auftrag geben: Summe ausgeben", ActivityKind.Talking)]
    [InlineData("mcp__floorzero__message", """{"to":"Paul Ebner","text":"Bitte prüfen\nDanke"}""", "Will Paul Ebner schreiben: Bitte prüfen …",
        ActivityKind.Talking)]
    [InlineData("mcp__floorzero__report", """{"state":"done","text":"Fertig"}""", "Will fertig melden: Fertig", ActivityKind.Talking)]
    [InlineData("mcp__floorzero__ask_ceo", """{"question":"Welches Trennzeichen?"}""", "Will dich fragen: Welches Trennzeichen?",
        ActivityKind.Waiting)]
    [InlineData("mcp__floorzero__plan", """{"action":"save"}""", "Will am Plan arbeiten", ActivityKind.Planning)]
    [InlineData("mcp__floorzero__show", """{"title":"Startseite"}""", "Will dir Startseite zeigen", ActivityKind.Talking)]
    [InlineData("mcp__floorzero__memory", """{"query":"CSV"}""", "Will mit dem Memory arbeiten", ActivityKind.Searching)]
    [InlineData("mcp__acme__search", """{"q":"x"}""", "Will acme benutzen", ActivityKind.Running)]
    public void Tool_call_is_told_in_words(string tool, string input, string text, ActivityKind kind) =>
        Assert.Equal(new Activity(kind, text), ActivityText.Of("tool", tool, input));

    [Theory]
    [InlineData("text", "Ich fange an.\nDann mehr.", "Ich fange an. …", ActivityKind.Talking)]
    [InlineData("turn", "Runde fertig", "Ist mit dieser Runde fertig", ActivityKind.Free)]
    [InlineData("turn_error", "Runde mit Fehler", "Ist mit dieser Runde nicht fertig geworden", ActivityKind.Free)]
    [InlineData("broken", "bad line", "Etwas hat nicht geklappt", ActivityKind.Running)]
    [InlineData("error", "failed", "Etwas hat nicht geklappt", ActivityKind.Running)]
    [InlineData("account", "signed out", "Das Konto lässt sich nicht nutzen", ActivityKind.Running)]
    [InlineData("tool_done", "t1", "Schritt erledigt", ActivityKind.Running)]
    [InlineData("session", "Claude Code 2.1.349, haiku", "Beginnt zu arbeiten", ActivityKind.Thinking)]
    [InlineData("limit_reached", "five_hour: rejected", "Das Konto ist vorerst aufgebraucht", ActivityKind.Running)]
    [InlineData("limit_extra", "five_hour: allowed", "Das Konto kostet jetzt extra", ActivityKind.Running)]
    [InlineData("limit", "five_hour: allowed_warning", "Das Konto ist bald aufgebraucht", ActivityKind.Thinking)]
    [InlineData("limit", "five_hour: allowed", "Meldet den Stand des Kontos", ActivityKind.Thinking)]
    [InlineData("question.blocking", "x", "Wartet auf deine Antwort", ActivityKind.Waiting)]
    [InlineData("Question.Blocking", "x", "Wartet auf deine Antwort", ActivityKind.Waiting)]
    [InlineData("question.answered", "Semikolon", "Du hast geantwortet: Semikolon", ActivityKind.Free)]
    [InlineData("question.answered", "", "Du hast geantwortet", ActivityKind.Free)]
    [InlineData("approval.granted", "x", "Du hast zugestimmt", ActivityKind.Free)]
    [InlineData("approval.refused", "x", "Du hast abgelehnt", ActivityKind.Free)]
    [InlineData("question.later", "x", "Neues zu einer Frage an dich", ActivityKind.Free)]
    [InlineData("approval.later", "x", "Neues zu einer Zustimmung", ActivityKind.Free)]
    [InlineData("device", "Der Laptop ist wieder da.", "Der Laptop ist wieder da.", ActivityKind.Free)]
    [InlineData("something.new", "x", "Etwas ist passiert", ActivityKind.Free)]
    public void Event_is_told_in_words(string kind, string summary, string text, ActivityKind activity) =>
        Assert.Equal(new Activity(activity, text), ActivityText.Of(kind, summary, null));

    [Theory]
    [InlineData("PreToolUse:Bash hook error: Angehalten, der CEO muss zustimmen. Mach weiter.",
        "Nicht ausgeführt, braucht erst deine Zustimmung", ActivityKind.Waiting)]
    [InlineData("Angehalten, der CEO muss zustimmen.", "Nicht ausgeführt, braucht erst deine Zustimmung", ActivityKind.Waiting)]
    [InlineData("Der CEO hat das abgelehnt. Such einen anderen Weg.", "Nicht ausgeführt, du hast es abgelehnt", ActivityKind.Running)]
    [InlineData("PreToolUse:Bash hook error: Dieser Ordner ist gesperrt.", "Nicht ausgeführt, der Wächter hat es gestoppt",
        ActivityKind.Running)]
    [InlineData("Der Wächter hat den Aufruf angehalten: Der Host ist nicht erreichbar.",
        "Nicht ausgeführt, der Wächter hat es gestoppt", ActivityKind.Running)]
    public void Call_that_did_not_run_is_never_told_as_done(string detail, string text, ActivityKind activity)
    {
        var named = text.Replace("Nicht ausgeführt", "Nicht ausgeführt (Bash)");

        Assert.Equal(new Activity(activity, named), ActivityText.Of("tool_denied", "Bash", detail));
        Assert.Equal(new Activity(activity, text), ActivityText.Of("tool_error", "t1", detail));
    }

    [Theory]
    [InlineData("Teleport", "Nicht ausgeführt (Teleport)")]
    [InlineData("mcp__floorzero__delegate", "Nicht ausgeführt (delegate)")]
    [InlineData("mcp__acme__search", "Nicht ausgeführt (acme)")]
    [InlineData("Ba\u202Esh", "Nicht ausgeführt (Bash)")]
    [InlineData("", "Nicht ausgeführt")]
    public void Refusal_names_the_tool(string tool, string text) =>
        Assert.Equal(text, ActivityText.Of("tool_denied", Regex.Unescape(tool), null).Text);

    [Fact]
    public void Only_what_the_guard_cannot_refuse_is_told_as_happening()
    {
        string[] unrefused = ["ToolSearch", "BashOutput", "TaskOutput",
            "TaskCreate", "TaskUpdate", "TaskList", "TaskGet", "TodoWrite"];
        string[] others = ["Skill", "Teleport", "mcp__acme__search", "mcp__floorzero__delegate", "mcp__floorzero__message",
            "mcp__floorzero__report", "mcp__floorzero__ask_ceo", "mcp__floorzero__plan", "mcp__floorzero__show",
            "mcp__floorzero__memory"];

        Assert.All(ToolNames.ReleasedTools.Concat(others).Except(unrefused),
            tool => Assert.StartsWith("Will ", Tool(tool).Text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Exit code 1")]
    public void Call_without_a_known_reason_is_told_carefully(string? detail)
    {
        Assert.Equal("Nicht ausgeführt (Bash)", ActivityText.Of("tool_denied", "Bash", detail).Text);
        Assert.Equal("Das hat nicht geklappt", ActivityText.Of("tool_error", "t1", detail).Text);
    }

    [Theory]
    [InlineData("done", "Will fertig melden")]
    [InlineData("blocked", "Will melden, dass es nicht weitergeht")]
    [InlineData("passed", "Will melden, dass alles gut ist")]
    [InlineData("changes", "Will melden, dass noch etwas fehlt")]
    [InlineData("progress", "Will melden")]
    public void Report_keeps_its_state(string state, string start)
    {
        Assert.Equal($"{start}: Stand", Tool("mcp__floorzero__report", new { state, text = "Stand" }).Text);
        Assert.Equal(state == "progress" ? "Will etwas melden" : start, Tool("mcp__floorzero__report", new { state }).Text);
    }

    [Theory]
    [InlineData("cd /work/shop\nrm -rf build", "Will ausführen: cd /work/shop …")]
    [InlineData("# Aufräumen\ngit push --force", "Will ausführen: git push --force")]
    [InlineData("# nur ein Hinweis", "Will ausführen: # nur ein Hinweis")]
    [InlineData("ls\r\n\r\n", "Will ausführen: ls")]
    [InlineData("ls\rrm a", "Will ausführen: ls …")]
    [InlineData("ls\u2028rm a", "Will ausführen: ls …")]
    [InlineData("ls\u0085rm a", "Will ausführen: ls …")]
    [InlineData("ls\vrm\fa", "Will ausführen: ls …")]
    [InlineData("ls\t-a", "Will ausführen: ls -a")]
    public void Command_shows_that_more_follows(string command, string text) =>
        Assert.Equal(text, Tool("Bash", new { command = Regex.Unescape(command) }).Text);

    [Fact]
    public void Sign_that_more_follows_counts_towards_the_length() =>
        Assert.Equal("Will ausführen: " + new string('a', 79) + "…", Tool("Bash", new { command = new string('a', 80) + "\nb" }).Text);

    [Theory]
    [InlineData("\u202Efdp.exe", "Will fdp.exe lesen")]
    [InlineData("a\u0000b\u001b\u200b.cs", "Will ab.cs lesen")]
    [InlineData("\u3164\u2800", "Will eine Datei lesen")]
    public void Invisible_signs_stay_out(string name, string text) =>
        Assert.Equal(text, Tool("Read", new { file_path = Regex.Unescape(name) }).Text);

    [Theory]
    [InlineData("## Ergebnis", "Ergebnis")]
    [InlineData("```json\n{\n```", "{")]
    [InlineData("---\n- eins", "eins")]
    [InlineData("> **Fertig.**", "Fertig.")]
    [InlineData("-5 Grad", "-5 Grad")]
    public void Message_shows_no_formatting_signs(string written, string shown)
    {
        var text = Regex.Unescape(written);

        Assert.Equal(shown, ActivityText.Of("text", text, null).Text);
        Assert.Equal($"Will Kai Nowak schreiben: {shown}", Tool("mcp__floorzero__message", new { to = "Kai Nowak", text }).Text);
    }

    [Theory]
    [InlineData(@"C:\work\shop\src\**\*.cs", "**/*.cs")]
    [InlineData("/work/shop/summe.cs", "summe.cs")]
    [InlineData("src/a*/x.cs", "a*/x.cs")]
    public void Pattern_holds_no_fixed_folders(string pattern, string shown) =>
        Assert.Equal($"Will nach „{shown}“ suchen", Tool("Glob", new { pattern }).Text);

    [Theory]
    [InlineData("""{"person":"Kai No""", "mcp__floorzero__delegate", "Will einen Auftrag geben")]
    [InlineData("""{"to":"Kai No""", "mcp__floorzero__message", "Will eine Nachricht schreiben")]
    [InlineData("""{"skill":"rev""", "Skill", "Will einen Skill benutzen")]
    public void Half_a_name_is_not_used(string detail, string tool, string text) =>
        Assert.Equal(text, ActivityText.Of("tool", tool, detail).Text);

    [Fact]
    public void Only_as_much_of_the_input_is_read_as_the_list_holds()
    {
        var sentence = Tool("Write", new { content = new string('x', 5000), file_path = "a.cs" }).Text;

        Assert.Equal("Will eine Datei schreiben", sentence);
    }

    [Fact]
    public void Tool_without_a_name_is_still_a_tool() => Assert.Equal("Will ein Werkzeug benutzen", Tool(" ").Text);

    [Fact]
    public void Every_released_tool_has_a_sentence()
    {
        Assert.NotEmpty(ToolNames.ReleasedTools);
        Assert.All(ToolNames.ReleasedTools, tool =>
        {
            var sentence = Tool(tool).Text;

            Assert.NotEmpty(sentence);
            Assert.DoesNotContain("das Werkzeug", sentence);
            Assert.NotEqual("Will ein Werkzeug benutzen", sentence);
        });
    }

    [Fact]
    public void Unknown_tool_is_named_plainly() =>
        Assert.Equal(new Activity(ActivityKind.Running, "Will das Werkzeug Teleport benutzen"), Tool("Teleport", new { target = "x" }));

    [Theory]
    [InlineData("Read", "Will eine Datei lesen")]
    [InlineData("Write", "Will eine Datei schreiben")]
    [InlineData("Edit", "Will eine Datei ändern")]
    [InlineData("Grep", "Will etwas suchen")]
    [InlineData("LS", "Will sich einen Ordner ansehen")]
    [InlineData("WebSearch", "Will im Netz suchen")]
    [InlineData("WebFetch", "Will eine Seite lesen")]
    [InlineData("Bash", "Will einen Befehl ausführen")]
    [InlineData("Agent", "Will sich Hilfe holen")]
    [InlineData("Skill", "Will einen Skill benutzen")]
    [InlineData("mcp__floorzero__delegate", "Will einen Auftrag geben")]
    [InlineData("mcp__floorzero__message", "Will eine Nachricht schreiben")]
    [InlineData("mcp__floorzero__report", "Will etwas melden")]
    [InlineData("mcp__floorzero__ask_ceo", "Will dich etwas fragen")]
    [InlineData("mcp__floorzero__show", "Will dir etwas zeigen")]
    public void Broken_detail_gives_a_sentence_too(string tool, string text)
    {
        string?[] details = [null, "", "nope", "[1,2]", "\"x\"", "null", "{}", """{"file_path":5,"command":[],"url":"nope"}""",
            """{"a":"\ud800"}""", """{"file_path":" ","command":"\n"}"""];

        Assert.All(details, detail => Assert.Equal(text, ActivityText.Of("tool", tool, detail).Text));
    }

    [Theory]
    [InlineData("Will Kai Nowak einen Auftrag geben", """{"person":"Kai Nowak"}""", "mcp__floorzero__delegate")]
    [InlineData("Will einen Auftrag geben: Summe", """{"title":"Summe"}""", "mcp__floorzero__delegate")]
    [InlineData("Will Kai Nowak schreiben", """{"to":"Kai Nowak"}""", "mcp__floorzero__message")]
    [InlineData("Will eine Nachricht schreiben: Hallo", """{"text":"Hallo"}""", "mcp__floorzero__message")]
    public void Half_an_input_is_told_by_half(string text, string detail, string tool) =>
        Assert.Equal(text, ActivityText.Of("tool", tool, detail).Text);

    [Theory]
    [InlineData("""{"file_path":"C:\\work\\shop\\summe.cs","content":"class Su""", "Write", "Will summe.cs schreiben")]
    [InlineData("""{"state":"done","text":"Alles fertig und gepr""", "mcp__floorzero__report", "Will fertig melden: Alles fertig und gepr…")]
    [InlineData("""{"text":"Zeile eins\nZeile zw""", "mcp__floorzero__report", "Will melden: Zeile eins …")]
    [InlineData("""{"command":"echo a\""", "Bash", "Will ausführen: echo a…")]
    [InlineData("""{"command":"echo \u00e""", "Bash", "Will ausführen: echo…")]
    [InlineData("""{"file_path":"/work/shop/a.cs","edits":[{"old_string":"x""", "MultiEdit", "Will a.cs ändern")]
    [InlineData("""{"file_path":"/work/sho""", "Read", "Will eine Datei lesen")]
    public void Cut_input_still_gives_what_it_holds(string detail, string tool, string text) =>
        Assert.Equal(text, ActivityText.Of("tool", tool, detail).Text);

    [Theory]
    [InlineData(@"C:\work\shop\src\summe.cs")]
    [InlineData("/work/shop/src/summe.cs")]
    [InlineData(@"\\server\share\summe.cs")]
    [InlineData("src/summe.cs/")]
    public void Sentence_holds_the_file_name_not_the_path(string path)
    {
        Assert.Equal("Will summe.cs lesen", Tool("Read", new { file_path = path }).Text);
        Assert.Equal("Will summe.cs schreiben", Tool("Write", new { file_path = path }).Text);
    }

    [Fact]
    public void Long_command_is_cut()
    {
        var sentence = Tool("Bash", new { command = new string('a', 500) }).Text;

        Assert.Equal("Will ausführen: " + new string('a', 79) + "…", sentence);
    }

    [Fact]
    public void Command_of_80_characters_stays_whole() =>
        Assert.Equal("Will ausführen: " + new string('a', 80), Tool("Bash", new { command = new string('a', 80) }).Text);

    [Fact]
    public void Cut_never_splits_a_character()
    {
        var sentence = Tool("Bash", new { command = new string('a', 78) + "😀bc" }).Text;

        Assert.Equal("Will ausführen: " + new string('a', 78) + "…", sentence);
    }

    [Fact]
    public void Long_message_stays_one_short_line()
    {
        var sentence = ActivityText.Of("text", new string('a', 5000), null).Text;

        Assert.Equal(new string('a', 199) + "…", sentence);
    }

    [Fact]
    public void Empty_text_still_has_a_sentence() =>
        Assert.Equal("Schreibt eine Nachricht", ActivityText.Of("text", "\n  ", null).Text);
}
