using System.Text;
using System.Text.Json;
using FloorZero.Core.Events;

namespace FloorZero.Data;

internal sealed class OutboxJournal(string folder, TimeProvider time, JournalAccess? access = null) : IDisposable
{
    private const string Extension = ".jsonl";

    private static readonly TimeSpan EmptyFileGrace = TimeSpan.FromMinutes(1);

    private readonly JournalAccess _access = access ?? JournalAccess.Disk;
    private readonly string _owner = Guid.NewGuid().ToString("N");
    private readonly Lock _gate = new();
    private Stream? _current;
    private string? _currentPath;
    private int _sequence;

    public string Folder => folder;

    private string RejectedFolder => Path.Combine(folder, "rejected");

    public void Append(FloorEvent floorEvent)
    {
        var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(floorEvent) + "\n");
        lock (_gate)
        {
            try
            {
                _current ??= Create();
                _current.Write(line);
            }
            catch
            {
                // A torn line must not swallow the next one
                Close();
                throw;
            }
        }
    }

    public void Seal()
    {
        lock (_gate)
        {
            Close();
        }
    }

    public IReadOnlyList<string> Pending()
    {
        if (!Directory.Exists(folder)) return [];
        // List first: a file created meanwhile must not count as foreign
        var paths = _access.List(folder, "*" + Extension);
        string? own;
        lock (_gate)
        {
            own = _currentPath;
        }

        return paths.Where(path => path != own).Order().ToList();
    }

    public JournalRead Read(string path)
    {
        try
        {
            using var stream = _access.OpenRead(path);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var events = new List<FloorEvent>();
            var bad = 0;
            while (reader.ReadLine() is { } line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (Parse(line) is { } floorEvent) events.Add(floorEvent);
                else bad++;
            }

            // A writer on Linux creates and locks in two steps, so a fresh empty file may belong to a live one
            var empty = events.Count == 0 && bad == 0;
            return empty && time.GetUtcNow() - File.GetLastWriteTimeUtc(path) < EmptyFileGrace
                ? JournalRead.Of(JournalFileState.Young)
                : new JournalRead(JournalFileState.Ready, events, bad);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return JournalRead.Of(JournalFileState.Gone);
        }
        catch (IOException)
        {
            return JournalRead.Of(JournalFileState.Locked);
        }
    }

    public void Delete(string path) => _access.Delete(path);

    public bool IsRejected(Guid uid) => File.Exists(RejectedPath(uid));

    public void Reject(FloorEvent floorEvent)
    {
        Directory.CreateDirectory(RejectedFolder);
        File.WriteAllText(RejectedPath(floorEvent.Uid), JsonSerializer.Serialize(floorEvent));
    }

    private string RejectedPath(Guid uid) => Path.Combine(RejectedFolder, $"{uid:N}.json");

    public void Dispose() => Seal();

    private Stream Create()
    {
        Directory.CreateDirectory(folder);
        while (true)
        {
            var path = Path.Combine(folder, $"{_owner}-{++_sequence:D6}{Extension}");
            var stream = _access.Create(path);
            if (File.Exists(path))
            {
                _currentPath = path;
                return stream;
            }

            // Another host took the fresh file away before the lock held
            stream.Dispose();
        }
    }

    private void Close()
    {
        var stream = _current;
        _current = null;
        _currentPath = null;
        try
        {
            stream?.Dispose();
        }
        catch (Exception exception) when (DiskFault.Is(exception))
        {
            // Unbuffered writes are already with the operating system
        }
    }

    private static FloorEvent? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<FloorEvent>(line) is { Kind: not null, Summary: not null } floorEvent ? floorEvent : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
