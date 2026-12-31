using System.Globalization;
using System.Runtime.InteropServices;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.Commands;

public sealed class AppCommand(HostStartup startup, TextReader input, TextWriter output, Action<string> openBrowser, AppOptions? options = null)
{
    public const string Usage = "floorzero app [--port <n>] [--no-browser]";

    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        if (Parse(arguments) is not var (port, browser))
        {
            await output.WriteLineAsync(Usage);
            return 1;
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var interrupt = StopOn(PosixSignal.SIGINT, stop);
        using var terminate = StopOn(PosixSignal.SIGTERM, stop);
        try
        {
            var state = new AppState(TimeProvider.System);
            await using var endpoint = await AppEndpoint.StartAsync(
                (options ?? new AppOptions()) with { Port = port }, state, TimeProvider.System, stop.Token);
            Action<string> show = browser ? openBrowser : output.WriteLine;
            show(endpoint.NewLink());
            await OpenHostAsync(state, stop.Token);
            await AnswerInputAsync(() => show(endpoint.NewLink()), stop.Token);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }

        return 0;
    }

    private async Task OpenHostAsync(AppState state, CancellationToken ct)
    {
        try
        {
            state.Set(HostPhase.Ready, opened: await startup.OpenAsync(ct));
        }
        catch (HostException exception)
        {
            state.Set(HostPhase.Blocked, exception.Message);
        }
    }

    private async Task AnswerInputAsync(Action showWindow, CancellationToken ct)
    {
        // The console blocks and knows no cancellation
        while (await Task.Run(input.ReadLine, CancellationToken.None).WaitAsync(ct) is { } line)
        {
            if (line.Trim() == "o") showWindow();
        }

        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
    }

    private static PosixSignalRegistration StopOn(PosixSignal signal, CancellationTokenSource stop) =>
        PosixSignalRegistration.Create(signal, context =>
        {
            context.Cancel = true;
            stop.Cancel();
        });

    private static (int Port, bool Browser)? Parse(IReadOnlyList<string> arguments)
    {
        var (port, browser) = (0, true);
        for (var index = 0; index < arguments.Count; index++)
        {
            if (arguments[index] == "--no-browser")
            {
                browser = false;
            }
            else if (arguments[index] != "--port" || ++index == arguments.Count
                || !int.TryParse(arguments[index], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port > 65535)
            {
                return null;
            }
        }

        return (port, browser);
    }
}
