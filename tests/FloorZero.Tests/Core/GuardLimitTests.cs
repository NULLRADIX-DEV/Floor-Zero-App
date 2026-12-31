using FloorZero.Core.Guarding;
using System.Diagnostics;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

[Collection("Timing")]
public sealed class GuardLimitTests : IDisposable
{
    private const int Limit = 64 * 1024;
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string> Names() =>
        ["repeated scheme", "echo of scheme", "one deep path", "one path with dots", "many deep paths", "many distinct paths", "many colons"];

    private static string Build(string name, int size) => name switch
    {
        "repeated scheme" => string.Concat(Enumerable.Repeat("https:", size / 6)),
        "echo of scheme" => "echo " + string.Concat(Enumerable.Repeat("https://a.b:", size / 14)),
        "one deep path" => "cat " + string.Concat(Enumerable.Repeat("a/", (size - 4) / 2)),
        "one path with dots" => "cat " + string.Concat(Enumerable.Repeat("../a/", (size - 4) / 5)),
        "many deep paths" => "cat " + string.Join(' ', Enumerable.Repeat("../../../a/b/c/d/e/f/g/h/i/j", size / 34)),
        "many distinct paths" => "cat " + string.Join(' ', Enumerable.Range(0, size / 34).Select(i => $"/c/p{i}/a/b/c/d/e/f/x")),
        _ => "docker run " + string.Concat(Enumerable.Repeat("a:", (size - 11) / 2)),
    };

    private double Best(string text)
    {
        var best = double.MaxValue;
        for (var run = 0; run < 5; run++) best = Math.Min(best, Time(text));
        return best;
    }

    // In turns, so a quiet moment counts for both
    private (double First, double Second) BestInTurns(string first, string second)
    {
        var best = (First: double.MaxValue, Second: double.MaxValue);
        for (var run = 0; run < 5; run++) best = (Math.Min(best.First, Time(first)), Math.Min(best.Second, Time(second)));
        return best;
    }

    private double Time(string text)
    {
        var watch = Stopwatch.StartNew();
        var decision = _world.Decide("Bash", text);
        var time = watch.Elapsed.TotalMilliseconds;
        Assert.NotEqual("error", decision.Rule);
        return time;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Doubling_a_large_text_costs_at_most_about_three_times(string name)
    {
        _world.Decide("Bash", "cat a");
        var (half, full) = BestInTurns(Build(name, Limit / 2), Build(name, Limit));

        Assert.True(full < 3 * half + 100 && full < 2000, $"{name}: {half:F1} ms for half, {full:F1} ms for the full text");
    }

    [Fact]
    public void Nested_docker_runs_are_decided_in_time()
    {
        var text = string.Concat(Enumerable.Repeat("docker run env ", 40));
        _world.Decide("Bash", "cat a");
        var watch = Stopwatch.StartNew();

        var decision = _world.Decide("Bash", text);

        Assert.True(watch.ElapsedMilliseconds < 1000, $"{watch.ElapsedMilliseconds} ms");
        Assert.NotEqual("error", decision.Rule);
    }

    private static string DockerChain(int count) =>
        "docker run --entrypoint docker docker " + string.Concat(Enumerable.Repeat("run --entrypoint docker docker ", count)) + "ls";

    [Fact]
    public void Long_chain_of_docker_in_docker_is_stopped_in_time()
    {
        _world.Decide("Bash", "cat a");
        var half = Best(DockerChain(195));
        var full = Best(DockerChain(390));

        Assert.True(full < 6 * half + 100 && full < 10_000, $"{half:F1} ms for half, {full:F1} ms for the full text");
        Assert.Equal("unclear", _world.Decide("Bash", DockerChain(390)).Rule);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(600)]
    public void Many_dirname_substitutions_are_decided_in_time(int count)
    {
        var text = "F=src/a.txt; " + string.Join("; ", Enumerable.Repeat("ls \"$(dirname \"$F\")\"", count));
        _world.Decide("Bash", "cat a");
        var watch = Stopwatch.StartNew();

        var decision = _world.Decide("Bash", text);

        Assert.True(watch.ElapsedMilliseconds < 2000, $"{watch.ElapsedMilliseconds} ms");
        Assert.NotEqual("error", decision.Rule);
    }

    private static string DirnameOfValues(int count)
    {
        var assignments = Enumerable.Range(0, count).Select(i => $"V{i}=a{i}");
        var calls = Enumerable.Range(0, count).Chunk(count / 10).Select(chunk => "dirname " + string.Join(' ', chunk.Select(i => $"$V{i}")));
        return string.Join("; ", assignments.Concat(calls));
    }

    [Fact]
    public void Dirname_of_many_known_values_is_decided_in_time()
    {
        _world.Decide("Bash", "cat a");
        var half = Best(DirnameOfValues(450));
        var full = Best(DirnameOfValues(900));

        Assert.True(full < 6 * half + 100 && full < 10_000, $"{half:F1} ms for half, {full:F1} ms for the full text");
    }

    [Fact]
    public void Large_field_of_another_tool_is_decided_in_time()
    {
        var text = string.Concat(Enumerable.Repeat("https:", Limit / 6));
        var input = System.Text.Json.JsonSerializer.Serialize(new { url = text, path = text });
        _world.Decide("Bash", "cat a");
        var watch = Stopwatch.StartNew();

        var decision = _world.Decide("mcp__x__fetch", input);

        Assert.True(watch.ElapsedMilliseconds < 2000, $"{watch.ElapsedMilliseconds} ms");
        Assert.NotEqual("error", decision.Rule);
    }

    [Fact]
    public void Sum_of_all_fields_of_a_tool_call_is_limited()
    {
        var field = string.Concat(Enumerable.Repeat("https:", Limit / 6));
        var fields = Enumerable.Range(0, 60).ToDictionary(i => "path" + i, _ => field);
        var input = System.Text.Json.JsonSerializer.Serialize(fields);
        _world.Decide("Bash", "cat a");
        var watch = Stopwatch.StartNew();

        var decision = _world.Decide("mcp__x__fetch", input);

        Assert.True(watch.ElapsedMilliseconds < 2000, $"{watch.ElapsedMilliseconds} ms");
        Assert.Equal("unclear", decision.Rule);
    }

    [Fact]
    public void Many_absolute_cd_in_a_loop_are_decided_in_time()
    {
        var text = "for p in a b; do " + string.Concat(Enumerable.Range(0, 40).Select(i => $"cd {{root:g}}/d{i}; ")) + "ls; done";
        var watch = Stopwatch.StartNew();

        var decision = _world.Decide("Bash", text);

        Assert.True(watch.ElapsedMilliseconds < 1000, $"{watch.ElapsedMilliseconds} ms");
        Assert.True(decision.Rule != "error", decision.Reason);
    }

    public static TheoryData<string, string, string> EndsOfLimits() => new()
    {
        { "Bash", "cat " + string.Concat(Enumerable.Repeat("x ", 2100)) + "{blocked:g}/a.txt", "words" },
        { "Bash", "tool --files=" + string.Join(',', Enumerable.Repeat("a", 150)) + ",../blocked/a.txt", "equal parts" },
        { "Bash", "echo " + new string('a', Limit + 10) + "; cat {blocked:g}/a.txt", "text" },
        { "Bash", "((((((((((( cat {blocked:g}/a.txt )))))))))))", "depth" },
        { "Bash", "curl \"https://blocked.contoso.test/x?" + string.Concat(Enumerable.Repeat("a:", 250)) + "\"", "colons" },
        { "Bash", "cat " + string.Concat(Enumerable.Repeat("x:", 150)) + "{blocked:g}/a.txt", "parts" },
        { "mcp__files__open", "{\"a_path\":\"" + new string('a', Limit) + "\",\"b_path\":\"" + new string('a', Limit) + "\",\"path\":\"{blocked:g}/a.txt\"}", "sum of fields" },
        { "mcp__files__open", "{\"items\":[" + string.Join(',', Enumerable.Repeat("1", 5200)) + "],\"path\":\"{blocked:g}/a.txt\"}", "nodes" },
        { "Bash", "for p in a; do " + string.Concat(Enumerable.Range(0, 60).Select(i => $"cat {{blocked:g}}/a{i}; cd {{root:g}}/d{i}; ")) + "done", "calls" },
    };

    [Theory]
    [MemberData(nameof(EndsOfLimits))]
    public void Text_over_a_limit_with_a_blocked_target_at_the_end_is_stopped(string tool, string text, string limit)
    {
        var decision = _world.Decide(tool, text);

        Assert.True(decision.Verdict != Verdict.Allow && decision.Rule != "error", $"{limit}: {decision.Rule}: {decision.Reason}");
    }
}
