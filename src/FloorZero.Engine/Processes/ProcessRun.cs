using System.Diagnostics;
using System.Text;
using FloorZero.Engine.Claude;

namespace FloorZero.Engine;

public sealed record ProcessOutput(int ExitCode, string Output, string Error);

public sealed class OutputTooLargeException() : Exception("the program wrote more than allowed");

public static class ProcessRun
{
    public static async Task<ProcessOutput> RunAsync(ProcessStartInfo info, string? input, CancellationToken ct, int? maxOutput = null)
    {
        info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
        // Not ended with the job handle, so helpers in the background survive a call that succeeds
        var (started, attached) = ChildProcessJob.Start(info, killOnClose: false);
        using var process = started;
        using var job = attached;
        var output = maxOutput is { } limit ? ReadAtMostAsync(process, job, limit) : process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        var written = WriteAsync(process.StandardInput, input);

        try
        {
            await Task.WhenAll(process.WaitForExitAsync(CancellationToken.None), output, error, written).WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            Stop(process, job);
            await process.WaitForExitAsync(CancellationToken.None);
            await DrainAsync(output, error, written);
            throw;
        }

        return new ProcessOutput(process.ExitCode, await output, await error);
    }

    // Stops the program instead of holding all of an endless output in memory
    private static async Task<string> ReadAtMostAsync(Process process, ChildProcessJob job, int limit)
    {
        var text = new StringBuilder();
        var block = new char[64 * 1024];
        int read;
        while ((read = await process.StandardOutput.ReadAsync(block)) > 0)
        {
            if (text.Length + read > limit)
            {
                Stop(process, job);
                throw new OutputTooLargeException();
            }

            text.Append(block, 0, read);
        }

        return text.ToString();
    }

    private static async Task WriteAsync(StreamWriter stdin, string? input)
    {
        try
        {
            await using (stdin)
            {
                if (input is not null) await stdin.WriteAsync(input);
            }
        }
        catch (IOException)
        {
            // the process ended before it read everything
        }
    }

    private static async Task DrainAsync(params Task[] streams)
    {
        try
        {
            await Task.WhenAll(streams).WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or ObjectDisposedException or OutputTooLargeException)
        {
        }
    }

    private static void Stop(Process process, ChildProcessJob job)
    {
        if (OperatingSystem.IsWindows())
        {
            job.Terminate();
            return;
        }

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
    }
}
