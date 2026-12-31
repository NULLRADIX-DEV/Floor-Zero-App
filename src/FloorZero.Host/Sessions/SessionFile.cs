using System.Text.Json;
using System.Text.Json.Serialization;
using FloorZero.Core;
using FloorZero.Core.Sessions;
using FloorZero.Core.Text;

namespace FloorZero.Host.Sessions;

public sealed record StoredLine(Guid Id, string Text);

public sealed record StoredEnding(SessionEnding Ending, string? HoldReason);

// What must survive a kill or a lost database, written before the database is
public sealed class SessionFile
{
    private const int Attempts = 20;

    private static readonly JsonSerializerOptions Options = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        // Names, so that a new ending does not change what old files mean
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lock _lock = new();
    private readonly string _path;
    private Content _content;

    private SessionFile(string path, Content content) => (_path, _content) = (path, content);

    public bool Exists => File.Exists(_path);

    public string? ClaudeSessionId => Current.ClaudeSessionId;

    // Messages of the CEO that Claude has not read
    public IReadOnlyList<StoredLine> Unread => Current.Unread;

    public StoredEnding? Ending => Current.Ending;

    private Content Current
    {
        get
        {
            lock (_lock)
            {
                return _content;
            }
        }
    }

    public static SessionFile Open(Guid sessionId)
    {
        var path = Path.Combine(FloorZeroPaths.Sessions, $"{sessionId:N}.json");
        if (!File.Exists(path))
        {
            return new SessionFile(path, new Content(null, [], null));
        }

        try
        {
            var content = JsonSerializer.Deserialize<Content>(File.ReadAllBytes(path), Options);
            return new SessionFile(path, content ?? throw Broken(path));
        }
        catch (JsonException)
        {
            throw Broken(path);
        }
    }

    public Guid Add(string text)
    {
        var line = new StoredLine(Guid.NewGuid(), SecretRedactor.Redact(text));
        Change(content => content with { Unread = [.. content.Unread, line] });
        return line.Id;
    }

    // The line leaves and the id enters in one write, never one without the other
    public void Read(Guid lineId, string? claudeSessionId = null) => Change(content =>
        (claudeSessionId ?? content.ClaudeSessionId) is { } id
            ? content with { ClaudeSessionId = id, Unread = [.. content.Unread.Where(line => line.Id != lineId)] }
            : content);

    // What an older run left in the database
    public void Seed(IReadOnlyList<string> messages, string? claudeSessionId) => Change(content => content with
    {
        ClaudeSessionId = claudeSessionId,
        Unread = [.. messages.Select(text => new StoredLine(Guid.NewGuid(), SecretRedactor.Redact(text)))],
    });

    public void KeepEnding(StoredEnding? ending) => Change(content => content with { Ending = ending });

    public void Delete() => File.Delete(_path);

    private static HostException Broken(string path) =>
        new($"Die Datei der Sitzung ist nicht lesbar: {path}. Bitte reparieren oder umbenennen.");

    private void Change(Func<Content, Content> change)
    {
        lock (_lock)
        {
            var next = change(_content);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(next, Options);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    AtomicFile.Write(_path, bytes);
                    _content = next;
                    return;
                }
                // Windows refuses the rename while somebody reads the file
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < Attempts)
                {
                    Thread.Sleep(10);
                }
            }
        }
    }

    private sealed record Content(string? ClaudeSessionId, IReadOnlyList<StoredLine> Unread, StoredEnding? Ending);
}
