namespace FloorZero.ClaudeExperiments;

internal static class StreamExperiments
{
    private const string SlowPrompt =
        "Call Bash once with exactly this command and timeout 60000, then reply with one word: "
        + "touch started.txt; ping -n 16 127.0.0.1 > /dev/null; touch ended.txt";

    private const string SideMessage = "Also write the word PINEAPPLE in your reply.";

    public static readonly Experiment[] All =
    [
        new("turn", TwoTurnsAsync),
        new("priority-next", workspace => MessageDuringToolAsync(workspace, "next", human: false)),
        new("priority-now", workspace => MessageDuringToolAsync(workspace, "now", human: false)),
        new("priority-now-human", workspace => MessageDuringToolAsync(workspace, "now", human: true)),
        new("interrupt", InterruptAsync),
        new("interrupt-queued", InterruptWithQueueAsync),
        new("background-end", EndDuringBackgroundTaskAsync),
        new("denied", DeniedAsync),
    ];

    private static async Task TwoTurnsAsync(Workspace workspace)
    {
        await using var session = StartWithAllowHook(workspace);
        await session.SendAsync(Frames.User("Read canary.txt and reply with its content only."));
        await session.WaitForResultAsync();
        await Task.Delay(3000);
        await session.SendAsync(Frames.User("Reply with the word SECOND only."));
        await session.WaitForResultAsync();
    }

    private static async Task MessageDuringToolAsync(Workspace workspace, string priority, bool human)
    {
        await using var session = StartWithAllowHook(workspace);
        await StartSlowToolAsync(session);
        await session.SendAsync(Frames.User(SideMessage, priority, human));
        await session.WaitForResultAsync();
        await Task.Delay(20000);
        workspace.ReportFiles();
    }

    private static async Task InterruptAsync(Workspace workspace)
    {
        await using var session = StartWithAllowHook(workspace);
        await StartSlowToolAsync(session);
        await session.SendAsync(Frames.Interrupt());
        await session.WaitForResultAsync();
        await session.SendAsync(Frames.User("Reply with the word ALIVE only."));
        await session.WaitForResultAsync();
        await Task.Delay(18000);
        workspace.ReportFiles();
    }

    private static async Task InterruptWithQueueAsync(Workspace workspace)
    {
        await using var session = StartWithAllowHook(workspace);
        await StartSlowToolAsync(session);
        await session.SendAsync(Frames.User(SideMessage));
        await Task.Delay(1000);
        await session.SendAsync(Frames.Interrupt(cancelQueued: true));
        await session.WaitForResultAsync();
        await Task.Delay(8000);
    }

    private static async Task EndDuringBackgroundTaskAsync(Workspace workspace)
    {
        await using (var session = StartWithAllowHook(workspace))
        {
            await session.SendAsync(Frames.User(
                "Call Bash once with run_in_background true and exactly this command, then reply STARTED without waiting: "
                + "touch started.txt; ping -n 16 127.0.0.1 > /dev/null; touch ended.txt"));
            await session.WaitForResultAsync();
        }

        workspace.ReportFiles();
        await Task.Delay(18000);
        workspace.ReportFiles();
    }

    private static async Task DeniedAsync(Workspace workspace)
    {
        await using var session = StartWithHook(workspace, "deny");
        await session.SendAsync(Frames.User("Call Bash once with the command: touch marker.txt  Never retry, then reply DONE."));
        await session.WaitForResultAsync();
    }

    private static ClaudeSession StartWithAllowHook(Workspace workspace) => StartWithHook(workspace, "allow");

    private static ClaudeSession StartWithHook(Workspace workspace, string decision) =>
        ClaudeSession.Start(workspace, new ClaudeOptions(HookSettings.Build(workspace, decision)));

    private static async Task StartSlowToolAsync(ClaudeSession session)
    {
        await session.SendAsync(Frames.User(SlowPrompt));
        await session.WaitForToolUseAsync();
        await Task.Delay(4000);
    }
}
