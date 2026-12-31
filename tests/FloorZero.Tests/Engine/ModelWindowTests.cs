using FloorZero.Engine.Accounts;

namespace FloorZero.Tests.Engine;

public sealed class ModelWindowTests
{
    [Theory]
    [InlineData("seven_day_opus", "opus", true)]
    [InlineData("seven_day_opus", "sonnet", false)]
    [InlineData("seven_day_sonnet", "sonnet", true)]
    [InlineData("seven_day_sonnet", "haiku", false)]
    [InlineData("five_hour_haiku", "haiku", true)]
    [InlineData("seven_day_fable", "opus", false)]
    [InlineData("seven_day_fable", "fable", true)]
    public void Window_of_a_model_counts_only_for_it(string window, string model, bool applies)
    {
        Assert.Equal(applies, ModelWindow.AppliesTo(window, model));
    }

    [Theory]
    [InlineData("five_hour")]
    [InlineData("seven_day")]
    [InlineData("overage")]
    [InlineData("seven_day_something_new")]
    [InlineData("opus")]
    [InlineData("")]
    public void Unknown_window_counts_for_all(string window)
    {
        Assert.True(ModelWindow.AppliesTo(window, "haiku"));
    }

    [Theory]
    [InlineData("claude-opus-5-5", true)]
    [InlineData("Claude-Opus-5-5", true)]
    [InlineData("claude-sonnet-5-6", false)]
    public void Full_name_of_a_model_is_known(string model, bool applies)
    {
        Assert.Equal(applies, ModelWindow.AppliesTo("seven_day_opus", model));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("best")]
    [InlineData("opusplan")]
    [InlineData("opus-or-sonnet")]
    public void Unclear_name_of_a_model_counts_every_window(string model)
    {
        Assert.All(["seven_day_opus", "seven_day_sonnet"], window => Assert.True(ModelWindow.AppliesTo(window, model)));
    }

    [Fact]
    public void Without_a_model_every_window_counts()
    {
        Assert.True(ModelWindow.AppliesTo("seven_day_opus", null));
    }
}
