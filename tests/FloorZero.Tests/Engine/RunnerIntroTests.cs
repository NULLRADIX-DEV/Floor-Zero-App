using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FakeClaudeScript;

namespace FloorZero.Tests.Engine;

public sealed class RunnerIntroTests : RunnerTestBase
{
    private const string Finish =
        "Das Konto ist voll. Fehlt nur noch wenig, mach es fertig. Sonst committe, pushe deinen Branch, notiere den Stand und hör auf. Beginne nichts Neues.";

    [Fact]
    public async Task Finishing_message_does_not_ask_to_go_on()
    {
        var harness = Harness(apiKey: "sk-test-key");
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash)
            .Script(Init("s1"), WaitInput, Limit("rejected", Reset), Hang)
            .Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync().WaitAsync(Limit, Token);

        var messages = await harness.MessagesPerProcessAsync(3);
        Assert.Equal([Continue], messages[1]);
        Assert.Equal([Finish], messages[2]);
    }

    [Fact]
    public async Task Continue_text_is_not_repeated_after_a_process_that_took_nothing()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash)
            .Script(Init("s1"), Crash)
            .Script(Init("s1"), Accept, Result("fertig"));

        await harness.RunAsync().WaitAsync(Limit, Token);

        Assert.Equal([Continue], (await harness.MessagesPerProcessAsync(3))[2]);
    }

    [Fact]
    public async Task Waiting_message_follows_the_one_intro()
    {
        var harness = Harness();
        harness.WriteTranscript("s1");
        harness.Script(Init("s1"), Accept, Crash)
            .Script(Init("s1"), Crash)
            .Script(Init("s1"), Accept, Accept, Result("fertig"));
        var restarting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.BeforeStart = async index =>
        {
            if (index == 2)
            {
                restarting.SetResult();
                await gate.Task;
            }
        };
        var run = harness.RunAsync();
        await restarting.Task.WaitAsync(Limit, Token);

        await harness.Runner.SayAsync("Nachtrag", Token);
        gate.SetResult();

        await run.WaitAsync(Limit, Token);
        Assert.Equal([Continue, "Nachtrag"], (await harness.MessagesPerProcessAsync(3))[2]);
    }
}
