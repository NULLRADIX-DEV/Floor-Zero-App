using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Channels;
using FloorZero.Core.Events;

namespace FloorZero.Engine.Claude;

public sealed class ClaudeSession : IAsyncDisposable
{
    private static readonly TimeSpan ReleaseWait = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly ChildProcessJob _job;
    private readonly ErrorTail _errors;
    private readonly SecretMask _outputMask;
    private readonly bool _paid;
    // Unbounded on purpose: a slow reader never blocks Claude and no event is lost
    private readonly Channel<ClaudeEvent> _events = Channel.CreateUnbounded<ClaudeEvent>(new UnboundedChannelOptions { SingleWriter = true });
    private readonly Lock _releaseLock = new();
    private bool _released;
    private readonly SemaphoreSlim _writer = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<bool>> _interrupts = new();
    private readonly CancellationTokenSource _drainLimit = new();
    private readonly Lazy<Task> _disposal;
    private volatile string? _sessionId;
    private readonly OutputDrain _drain;
    private readonly OpenCalls _calls = new();
    private volatile bool _inputClosed;

    private ClaudeSession(Process process, ChildProcessJob job, ClaudeLaunch launch, IDictionary<string, string?> environment, DrainLimits limits)
    {
        _process = process;
        _job = job;
        _errors = new ErrorTail(ClaudeEnvironment.SecretValues(launch, environment));
        // Masking a short value would break numbers in the JSON lines
        _outputMask = new SecretMask(ClaudeEnvironment.SecretValues(launch, environment, ClaudeEnvironment.MinInheritedLength));
        _paid = launch.ApiKey is not null;
        _drain = new OutputDrain(limits.Idle, limits.Total, _drainLimit, TimeProvider.System);
        _disposal = new Lazy<Task>(DisposeCoreAsync);
        Exited = WaitForEndAsync(ReadOutputAsync(), ReadErrorsAsync());
    }

    public string? SessionId => _sessionId;

    public ChannelReader<ClaudeEvent> Events => _events.Reader;

    public Task<int> Exited { get; }

    public string ErrorOutput => _errors.ToString();

    public static Task<ClaudeSession> StartAsync(ClaudeLaunch launch, CancellationToken ct) => StartAsync(launch, DrainLimits.Default, ct);

    internal static Task<ClaudeSession> StartAsync(ClaudeLaunch launch, DrainLimits limits, CancellationToken ct) =>
        Task.Run(() => Start(launch, limits), ct);

    private static ClaudeSession Start(ClaudeLaunch launch, DrainLimits limits)
    {
        var info = ClaudeStartInfo.Create(launch);
        var (process, job) = ChildProcessJob.Start(info, killOnClose: true);
        try
        {
            return new ClaudeSession(process, job, launch, info.Environment, limits);
        }
        catch
        {
            job.Terminate();
            job.Dispose();
            KillQuietly(process);
            process.Dispose();
            throw;
        }
    }

    public Task SendAsync(string messageId, string text, CancellationToken ct) =>
        WriteLineAsync(ClaudeInput.UserMessage(messageId, text), ct);

    public async Task<bool> InterruptAsync(TimeSpan timeout, CancellationToken ct)
    {
        var requestId = Guid.NewGuid().ToString();
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _interrupts[requestId] = answer;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        try
        {
            await WriteLineAsync(ClaudeInput.Interrupt(requestId), deadline.Token);
            return await answer.Task.WaitAsync(deadline.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        finally
        {
            _interrupts.TryRemove(requestId, out _);
        }
    }

    public async Task StopAsync(TimeSpan grace)
    {
        if (Exited.IsCompleted)
        {
            return;
        }

        _job.RememberChildren();
        await CloseInputAsync(grace);
        if (await Task.WhenAny(Exited, Task.Delay(grace)) != Exited)
        {
            KillTree();
        }

        await Exited;
    }

    public ValueTask DisposeAsync() => new(_disposal.Value);

    private async Task DisposeCoreAsync()
    {
        await StopAsync(TimeSpan.Zero);
        _drainLimit.Dispose();
    }

    private async Task WriteLineAsync(string line, CancellationToken ct)
    {
        await _writer.WaitAsync(ct);

        Task write;
        try
        {
            if (_inputClosed || Exited.IsCompleted)
            {
                throw new InvalidOperationException("The Claude process has ended");
            }

            write = WriteAndReleaseAsync(line);
        }
        catch
        {
            _writer.Release();
            throw;
        }

        // The caller may stop waiting, the lock stays until the write ends so lines never mix
        _ = write.ContinueWith(static task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        // A child that inherited stdin can keep the write blocked after Claude ended
        if (await Task.WhenAny(write, Exited).WaitAsync(ct) != write)
        {
            throw new InvalidOperationException("The Claude process has ended");
        }

        await write;
    }

    private async Task WriteAndReleaseAsync(string line)
    {
        try
        {
            await _process.StandardInput.WriteAsync($"{line}\n".AsMemory());
            await _process.StandardInput.FlushAsync();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            throw new InvalidOperationException("The Claude process has ended", exception);
        }
        finally
        {
            _writer.Release();
        }
    }

    private async Task CloseInputAsync(TimeSpan grace)
    {
        // A write stuck on a full pipe holds the lock, the kill after the grace frees it
        if (!await _writer.WaitAsync(grace))
        {
            return;
        }

        try
        {
            if (!_inputClosed)
            {
                _inputClosed = true;
                _process.StandardInput.Close();
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }
        finally
        {
            _writer.Release();
        }
    }

    private void KillTree()
    {
        lock (_releaseLock)
        {
            if (_released)
            {
                return;
            }

            // The job ends everything at once, a tree kill walks every process of the machine
            if (OperatingSystem.IsWindows())
            {
                TerminateJob();
            }
            else
            {
                KillQuietly(_process);
            }
        }
    }

    private static void KillQuietly(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            try
            {
                process.Kill();
            }
            catch (Exception inner) when (inner is InvalidOperationException or Win32Exception)
            {
            }
        }
    }

    private async Task ReadOutputAsync()
    {
        try
        {
            await LineReader.ReadAsync(_process.StandardOutput, line => ClaudeEventReader.Read(_outputMask.Apply(line)).Select(_calls.Name).ToList().ForEach(Publish), _drain.MarkData, _drainLimit.Token);
        }
        finally
        {
            _events.Writer.TryComplete();
        }
    }

    private Task ReadErrorsAsync() => LineReader.ReadAsync(_process.StandardError, _errors.Append, _drain.MarkData, _drainLimit.Token);

    private void Publish(ClaudeEvent claudeEvent)
    {
        switch (claudeEvent)
        {
            case SessionStarted started:
                _sessionId = started.SessionId;
                break;
            case ControlAnswered answered when _interrupts.TryGetValue(answered.RequestId, out var interrupt):
                interrupt.TrySetResult(answered.Success);
                break;
            // The key can be split over deltas where no mask finds it
            case TextDelta when _paid:
                return;
        }

        _events.Writer.TryWrite(claudeEvent);
    }

    private async Task<int> WaitForEndAsync(Task output, Task errors)
    {
        try
        {
            await _process.WaitForExitAsync();
            TerminateJob();
            await _drain.WaitAsync(Task.WhenAll(output, errors));
            return _process.ExitCode;
        }
        finally
        {
            foreach (var interrupt in _interrupts.Values)
            {
                interrupt.TrySetResult(false);
            }

            await ReleaseHandlesAsync();
        }
    }

    // Process.Dispose leaves the redirected streams open, and nobody may dispose the session
    private async Task ReleaseHandlesAsync()
    {
        // A running write owns stdin, closing it underneath would throw
        var taken = await _writer.WaitAsync(ReleaseWait);
        try
        {
            _inputClosed = true;
            lock (_releaseLock)
            {
                _released = true;
            }

            DisposeQuietly(_process.StandardInput);
            DisposeQuietly(_process.StandardOutput);
            DisposeQuietly(_process.StandardError);
            DisposeQuietly(_job);
            DisposeQuietly(_process);
        }
        finally
        {
            if (taken)
            {
                _writer.Release();
            }
        }
    }

    // Closing stdin flushes, and the pipe is broken once Claude is gone
    private static void DisposeQuietly(IDisposable disposable)
    {
        try
        {
            disposable.Dispose();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
        }
    }

    // A failed cleanup must not keep Events and Exited from completing
    private void TerminateJob()
    {
        try
        {
            _job.Terminate();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
        }
    }
}
