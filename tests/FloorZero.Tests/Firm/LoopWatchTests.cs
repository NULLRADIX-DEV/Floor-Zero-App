using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Core.Firm;
using static FloorZero.Tests.Support.FirmSamples;

namespace FloorZero.Tests.Firm;

public sealed class LoopWatchTests
{
    private readonly LoopWatch watch = new(Now);
    private int calls;

    private static DateTimeOffset After(int minutes) => Now.AddMinutes(minutes);

    private static ToolCalled Called(string id, string input, string tool = "Bash", bool subagent = false) =>
        new(id, tool, JsonElement.Parse(input), subagent);

    private LoopKind? Call(bool fails, string input = """{"command":"make"}""", string tool = "Bash")
    {
        var id = $"call{++calls}";
        Assert.Null(watch.See(Called(id, input, tool)));
        return watch.See(new ToolFinished(id, fails, "out"));
    }

    private List<LoopKind?> Fail(int times, string input = """{"command":"make"}""") =>
        [.. Enumerable.Range(0, times).Select(_ => Call(fails: true, input))];

    [Fact]
    public void Tenth_same_failure_reports_once()
    {
        Assert.All(Fail(9), Assert.Null);
        Assert.Equal(LoopKind.SameFailure, Call(fails: true));
        Assert.All(Fail(20), Assert.Null);
    }

    [Fact]
    public void Success_between_starts_again()
    {
        Fail(9);
        Call(fails: false);

        Assert.All(Fail(9), Assert.Null);
        Assert.Equal(LoopKind.SameFailure, Call(fails: true));
    }

    [Theory]
    [InlineData("""{"command":"test"}""", "Bash")]
    [InlineData("""{"command":"make"}""", "PowerShell")]
    public void Another_call_starts_again(string input, string tool)
    {
        Fail(9);
        Assert.Null(Call(fails: true, input, tool));

        Assert.All(Fail(9), Assert.Null);
    }

    [Fact]
    public void Key_order_does_not_matter()
    {
        for (var i = 0; i < 5; i++)
        {
            Assert.Null(Call(fails: true, """{"a":1,"b":{"c":2,"d":3}}""", "Edit"));
            var found = Call(fails: true, """{"b":{"d":3,"c":2},"a":1}""", "Edit");

            Assert.Equal(i == 4 ? LoopKind.SameFailure : null, found);
        }
    }

    [Fact]
    public void Another_description_of_a_command_is_the_same_call()
    {
        Fail(9, """{"command":"make","description":"first"}""");

        Assert.Equal(LoopKind.SameFailure, Call(fails: true, """{"command":"make","description":"again"}"""));
    }

    [Fact]
    public void Interleaved_calls_are_matched_by_id()
    {
        var found = new List<LoopKind?>();
        for (var i = 0; i < 10; i++)
        {
            watch.See(Called($"main{i}", """{"command":"make"}"""));
            watch.See(Called($"sub{i}", """{"command":"make"}""", subagent: true));
            found.Add(watch.See(new ToolFinished($"sub{i}", true, "out")));
            watch.See(Called($"other{i}", """{"command":"test"}""", subagent: true));
            found.Add(watch.See(new ToolFinished($"main{i}", true, "out")));
        }

        Assert.Equal(18, found.IndexOf(LoopKind.SameFailure));
        Assert.Single(found, LoopKind.SameFailure);
    }

    [Fact]
    public void Result_without_a_call_is_left_out()
    {
        Fail(9);
        Assert.Null(watch.See(new ToolFinished("unknown", false, "out")));

        Assert.Equal(LoopKind.SameFailure, Call(fails: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failure_reports_again_only_after_new_progress(bool byReport)
    {
        watch.Tick("a", Now);
        Fail(10);
        Call(fails: false);
        Assert.All(Fail(10), Assert.Null);

        if (byReport) watch.Reported(Now);
        else watch.Tick("b", Now);

        Assert.All(Fail(9), Assert.Null);
        Assert.Equal(LoopKind.SameFailure, Call(fails: true));
    }

    [Fact]
    public void Sixty_quiet_minutes_report()
    {
        Assert.Null(watch.Tick("a", After(1)));
        Assert.Null(watch.Tick("a", After(59)));
        Assert.Equal(LoopKind.NoProgress, watch.Tick("a", After(60)));
        Assert.Null(watch.Tick("a", After(200)));
    }

    [Fact]
    public void New_fingerprint_resets_the_clock_and_allows_another_report()
    {
        watch.Tick("a", Now);
        Assert.Equal(LoopKind.NoProgress, watch.Tick("a", After(60)));

        Assert.Null(watch.Tick("b", After(70)));
        Assert.Null(watch.Tick("b", After(129)));
        Assert.Equal(LoopKind.NoProgress, watch.Tick("b", After(130)));
    }

    [Fact]
    public void Fingerprint_seen_before_is_no_progress()
    {
        watch.Tick("a", Now);
        watch.Tick("b", After(10));
        watch.Tick("a", After(30));

        Assert.Equal(LoopKind.NoProgress, watch.Tick("b", After(70)));
    }

    [Fact]
    public void Report_resets_the_clock()
    {
        watch.Reported(After(50));

        Assert.Null(watch.Tick("a", After(109)));
        Assert.Equal(LoopKind.NoProgress, watch.Tick("a", After(110)));
    }

    [Fact]
    public void Loop_of_the_main_agent_is_found_while_a_subagent_works()
    {
        var found = new List<LoopKind?>();
        for (var i = 0; i < 50; i++)
        {
            found.Add(Call(fails: true));
            watch.See(Called($"sub{i}", """{"command":"test"}""", subagent: true));
            found.Add(watch.See(new ToolFinished($"sub{i}", false, "out")));
        }

        Assert.Equal(18, found.IndexOf(LoopKind.SameFailure));
        Assert.Single(found, LoopKind.SameFailure);
    }

    [Fact]
    public void Call_without_a_result_is_forgotten_at_the_end_of_the_turn()
    {
        Fail(9);
        watch.See(Called("late", """{"command":"make"}"""));
        watch.See(new TurnEnded("session", false, "out", 0, null, null));

        Assert.Null(watch.See(new ToolFinished("late", true, "out")));
    }
}
