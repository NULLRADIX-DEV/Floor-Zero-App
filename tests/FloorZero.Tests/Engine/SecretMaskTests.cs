using System.Text.Json;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Engine;

public sealed class SecretMaskTests
{
    private const string Key = "sk-ant-secret-0000";

    [Fact]
    public void Plain_secret_is_replaced_everywhere()
    {
        Assert.Equal("a [entfernt] b [entfernt]", new SecretMask([Key]).Apply($"a {Key} b {Key}"));
    }

    [Theory]
    [InlineData("sk-\"quoted\"-key")]
    [InlineData("sk-back\\slash-key")]
    [InlineData("sk-ünï+<tag>-key")]
    public void Json_escaped_secret_is_replaced(string secret)
    {
        var line = JsonSerializer.Serialize(new { text = $"x {secret} y" });

        var masked = new SecretMask([secret]).Apply(line);

        Assert.Equal("{\"text\":\"x [entfernt] y\"}", masked);
    }

    [Fact]
    public void Node_style_escaping_is_replaced()
    {
        var line = "{\"text\":\"x sk-\\\"quoted\\\"-key y\"}";

        Assert.Equal("{\"text\":\"x [entfernt] y\"}", new SecretMask(["sk-\"quoted\"-key"]).Apply(line));
    }

    [Fact]
    public void Empty_secret_and_other_text_stay_untouched()
    {
        Assert.Equal("nothing here", new SecretMask([""]).Apply("nothing here"));
    }

    [Fact]
    public void Longer_secret_wins_over_a_shorter_one_inside_it()
    {
        Assert.Equal("[entfernt]", new SecretMask(["abc", "abcdef"]).Apply("abcdef"));
    }
}
