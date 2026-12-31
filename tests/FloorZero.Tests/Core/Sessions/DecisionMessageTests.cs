using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Core.Sessions;

public sealed class DecisionMessageTests
{
    [Fact]
    public void Only_command_and_folder_of_a_powershell_call_are_told()
    {
        var question = "Claude möchte etwas.\nDer Wächter kann nicht prüfen, was er dort tut.\nBefehl: ssh web1 ls\nIm Ordner: /w\n\nDateien, die der Befehl nennt:\n\nDatei: a.sh";

        var text = DecisionMessage.Of(true, question);

        Assert.Equal("Der CEO hat zugestimmt. Wiederhole genau diesen Aufruf:\nBefehl: ssh web1 ls\nIm Ordner: /w", text);
    }

    [Theory]
    [InlineData(true, "zugestimmt", "genau diesen Aufruf")]
    [InlineData(false, "abgelehnt", "anderen Weg")]
    public void Names_the_answer_and_the_call(bool granted, string answer, string next)
    {
        var text = DecisionMessage.Of(granted, "Grund\nOrdner: /w\nBash: rm -rf build");

        Assert.Contains(answer, text);
        Assert.Contains(next, text);
        Assert.EndsWith(":\nOrdner: /w\nBash: rm -rf build", text);
        Assert.DoesNotContain("Grund", text);
    }
}
