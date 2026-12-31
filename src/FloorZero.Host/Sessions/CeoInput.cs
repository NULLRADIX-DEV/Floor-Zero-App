using FloorZero.Core.Text;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Sessions;

// Lines of the CEO for the running session, on disk before they are sent
public sealed class CeoInput(TextReader reader, SessionFile file, TextWriter error)
{
    private readonly Lock _lock = new();
    private bool _closed;

    public async Task ForwardAsync(SessionRunner runner, Func<string?>? claudeSessionId = null)
    {
        try
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    await ForwardAsync(runner, line, claudeSessionId);
                }
            }
        }
        // Nobody awaits this task
        catch (Exception exception)
        {
            error.WriteLine($"Weitere Zeilen werden nicht mehr gelesen. {Failure.Describe(exception)}");
        }
    }

    // The session is being taken down, later lines are no longer kept for it
    public void Close()
    {
        lock (_lock)
        {
            _closed = true;
        }
    }

    private async Task ForwardAsync(SessionRunner runner, string line, Func<string?>? claudeSessionId)
    {
        Guid? stored = null;
        lock (_lock)
        {
            if (_closed)
            {
                error.WriteLine($"Die Sitzung ist beendet, nicht zugestellt: {SecretRedactor.Redact(line)}");
                return;
            }

            try
            {
                stored = file.Add(line);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                error.WriteLine($"Die Zeile ist nicht gespeichert. {Failure.Describe(exception)}");
            }
        }

        SecretNote.Say(error, line);
        try
        {
            Action? read = stored is { } id ? () => file.Read(id, claudeSessionId?.Invoke()) : null;
            await runner.SayAsync(new OutgoingMessage(line, read), CancellationToken.None);
        }
        // The run is over
        catch (InvalidOperationException)
        {
            var next = stored is null ? "Nicht zugestellt" : "Kommt beim nächsten `floorzero resume`";
            error.WriteLine($"{next}: {SecretRedactor.Redact(line)}");
        }
    }
}
