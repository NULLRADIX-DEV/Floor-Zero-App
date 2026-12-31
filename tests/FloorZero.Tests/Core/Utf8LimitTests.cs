using System.Text;
using FloorZero.Core.Text;

namespace FloorZero.Tests.Core;

public sealed class Utf8LimitTests
{
    private const string Suffix = " [gekürzt]";

    private static readonly UTF8Encoding Strict = new(false, true);

    [Fact]
    public void Short_text_is_unchanged()
    {
        Assert.Equal("Größe", Utf8Limit.Cut("Größe", 100));
    }

    [Fact]
    public void Text_at_the_limit_is_unchanged()
    {
        var text = new string('a', 50);

        Assert.Equal(text, Utf8Limit.Cut(text, 50));
    }

    [Fact]
    public void Limit_counts_the_suffix()
    {
        var cut = Utf8Limit.Cut(new string('a', 100), 50);

        Assert.EndsWith(Suffix, cut);
        Assert.Equal(50, Encoding.UTF8.GetByteCount(cut));
    }

    [Theory]
    [InlineData(40)]
    [InlineData(41)]
    [InlineData(42)]
    [InlineData(43)]
    public void Cut_keeps_emoji_whole(int maxBytes)
    {
        var cut = Utf8Limit.Cut(string.Concat(Enumerable.Repeat("😀", 50)), maxBytes);

        var bytes = Strict.GetBytes(cut);
        Assert.True(bytes.Length <= maxBytes);
        Assert.EndsWith(Suffix, cut);
        Assert.Equal(string.Concat(Enumerable.Repeat("😀", (cut.Length - Suffix.Length) / 2)) + Suffix, cut);
    }

    [Fact]
    public void Limit_below_the_suffix_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Utf8Limit.Cut(new string('a', 100), 5));
    }
}
