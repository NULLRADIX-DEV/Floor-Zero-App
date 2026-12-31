using FloorZero.Data;
using FloorZero.Host;

namespace FloorZero.Tests.Host;

public sealed class FailureTests
{
    private const string Detail = "Password=hunter2";

    [Fact]
    public void Own_messages_are_shown_as_they_are() => Assert.Equal("Bitte so.", Failure.Describe(new HostException("Bitte so.")));

    [Fact]
    public void Other_texts_are_never_passed_on()
    {
        foreach (var exception in new Exception[]
                 {
                     new ArgumentException(Detail), new InvalidOperationException(Detail), new IOException(Detail),
                     new UnauthorizedAccessException(Detail), new System.ComponentModel.Win32Exception(Detail), new TimeoutException(Detail),
                 })
        {
            var sentence = Failure.Describe(exception);

            Assert.DoesNotContain(Detail, sentence);
            Assert.Contains("Bitte", sentence);
            Assert.DoesNotContain("Exception", sentence);
        }
    }

    [Fact]
    public void Newer_schema_asks_for_an_update() =>
        Assert.Contains("aktualisieren", Failure.Describe(new SchemaTooNewException(9, 3)));
}
