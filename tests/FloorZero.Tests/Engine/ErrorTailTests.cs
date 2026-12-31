using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ErrorTailTests
{
    private const string Begin = "-----BEGIN RSA " + "PRIVATE KEY-----";
    private const string End = "-----END RSA " + "PRIVATE KEY-----";

    private readonly ErrorTail _tail = new([]);

    [Fact]
    public void Token_nobody_named_is_redacted()
    {
        var secret = TestSecret.GitHubToken();

        _tail.Append($"error near {secret} here");

        Assert.Equal("error near [entfernt] here\n", _tail.ToString());
    }

    [Fact]
    public void Key_over_several_lines_is_redacted()
    {
        Append("before", Begin, "MIIEabc", "def", End, "after");

        Assert.Equal("before\n[entfernt]\nafter\n", _tail.ToString());
    }

    [Fact]
    public void Key_on_one_line_keeps_the_lines_after_it()
    {
        Append($"{Begin} MIIEabc {End}", "after");

        Assert.Equal("[entfernt]\nafter\n", _tail.ToString());
    }

    [Fact]
    public void Key_without_an_end_does_not_swallow_all_later_lines()
    {
        Append(Begin);
        Append([.. Enumerable.Repeat("MIIEabc", 200)]);

        Append("later error");

        Assert.Equal("[entfernt]\nlater error\n", _tail.ToString());
    }

    [Fact]
    public void Known_key_and_other_secrets_in_one_text_are_both_hidden()
    {
        var token = TestSecret.GitHubToken();
        var key = "own-" + TestSecret.GitHubToken();
        var tail = new ErrorTail([key]);

        tail.Append($"refused {key}, seen {token}");
        tail.Append(Begin);
        tail.Append(key);
        tail.Append(End);

        Assert.Equal("refused [entfernt], seen [entfernt]\n[entfernt]\n", tail.ToString());
    }

    private void Append(params string[] lines)
    {
        foreach (var line in lines) _tail.Append(line);
    }
}
