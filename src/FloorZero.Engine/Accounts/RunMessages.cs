namespace FloorZero.Engine.Accounts;

internal sealed class RunMessages
{
    private readonly Lock _lock = new();
    private readonly List<Message> _entries = [];
    private Action? _wake;
    private bool _closed;
    private bool _worked;

    public RunMessages(params IReadOnlyList<OutgoingMessage> first) => _entries.AddRange(first.Select(Single));

    public bool Worked
    {
        get
        {
            lock (_lock)
            {
                return _worked;
            }
        }
    }

    public int AcceptedCount
    {
        get
        {
            lock (_lock)
            {
                return _entries.Count(message => message.Accepted);
            }
        }
    }

    public bool AllAccepted
    {
        get
        {
            lock (_lock)
            {
                return _entries.TrueForAll(message => message.Accepted);
            }
        }
    }

    public void Add(OutgoingMessage message)
    {
        Action? wake;
        lock (_lock)
        {
            if (_closed)
            {
                throw new InvalidOperationException("The run has ended");
            }

            _entries.Add(Single(message));
            wake = _wake;
        }

        wake?.Invoke();
    }

    public IDisposable Attach(Action wake)
    {
        lock (_lock)
        {
            _wake = wake;
        }

        return new Detach(this, wake);
    }

    // Marks them as sent before the write, so a blocked write counts as waiting time
    public IReadOnlyList<Message> TakeUnsent(DateTimeOffset at)
    {
        lock (_lock)
        {
            var unsent = _entries.Where(message => message.Id is null).ToList();
            unsent.ForEach(message => (message.Id, message.SentAt) = (Guid.NewGuid().ToString(), at));
            return unsent;
        }
    }

    public void Accept(string id)
    {
        IReadOnlyList<OutgoingMessage> read = [];
        lock (_lock)
        {
            if (_entries.FirstOrDefault(message => message.Id == id) is { } message)
            {
                read = message.Accepted ? [] : message.Originals;
                message.Accepted = true;
                _worked = true;
            }
        }

        // Outside the lock, a receiver may say something
        foreach (var original in read)
        {
            original.Accepted?.Invoke();
        }
    }

    public void Queue(string id)
    {
        lock (_lock)
        {
            if (_entries.FirstOrDefault(message => message.Id == id) is { } message)
            {
                message.Queued = true;
            }
        }
    }

    // A queued message waits for its turn, while none runs it has to be read like any other
    public DateTimeOffset? OldestWaitingSince(DateTimeOffset? idleSince)
    {
        lock (_lock)
        {
            return _entries
                .Where(message => message.Id is not null && !message.Accepted && (!message.Queued || idleSince is not null))
                .Min(message => message.Queued && idleSince > message.SentAt ? idleSince : message.SentAt);
        }
    }

    // The run only ends once every message was taken
    public bool TryClose()
    {
        lock (_lock)
        {
            if (!AllAccepted)
            {
                return false;
            }

            _closed = true;
            return true;
        }
    }

    // Closing and listing in one step, so a message said at the very end is listed or refused
    public IReadOnlyList<string> Close()
    {
        lock (_lock)
        {
            _closed = true;
            return [.. _entries.Where(message => !message.Accepted).SelectMany(message => message.Originals).Select(original => original.Text)];
        }
    }

    // Everything not accepted goes into one message for the next process, behind the new intro
    public void Rebase(string? intro)
    {
        lock (_lock)
        {
            var waiting = _entries.Where(message => !message.Accepted).SelectMany(message => message.Originals).ToList();
            _entries.RemoveAll(message => !message.Accepted);
            if (intro is not null || waiting.Count > 0)
            {
                var texts = waiting.Select(original => original.Text);
                _entries.Add(new Message(string.Join("\n\n", intro is null ? texts : [intro, .. texts]), waiting));
            }
        }
    }

    private static Message Single(OutgoingMessage message) => new(message.Text, [message]);

    private void Release(Action wake)
    {
        lock (_lock)
        {
            if (_wake == wake)
            {
                _wake = null;
            }
        }
    }

    private sealed class Detach(RunMessages owner, Action wake) : IDisposable
    {
        public void Dispose() => owner.Release(wake);
    }
}
