using FloorZero.Engine.Claude;

namespace FloorZero.Engine.Accounts;

// Writes and interrupts run beside the loop, a blocked pipe must not stop it
internal sealed class OutgoingWork(ClaudeSession session, Action sendDone)
{
    private Task _sending = Task.CompletedTask;
    private Task _interrupt = Task.CompletedTask;

    public bool Busy { get; private set; }

    public void Send(IReadOnlyList<Message> batch, CancellationToken ct)
    {
        Busy = true;
        _sending = SendAsync(batch, ct);
    }

    public void Interrupt(TimeSpan wait, CancellationToken ct) => _interrupt = InterruptAsync(wait, ct);

    public void SendFinished() => Busy = false;

    public Task EndAsync() => Task.WhenAll(_sending, _interrupt);

    private async Task SendAsync(IReadOnlyList<Message> batch, CancellationToken ct)
    {
        try
        {
            foreach (var message in batch)
            {
                await session.SendAsync(message.Id!, message.Text, ct);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The process ended or the loop stopped, the next process gets what was not accepted
        }
        finally
        {
            sendDone();
        }
    }

    private async Task InterruptAsync(TimeSpan wait, CancellationToken ct)
    {
        try
        {
            await session.InterruptAsync(wait, ct);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
