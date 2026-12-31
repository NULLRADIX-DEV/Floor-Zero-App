using System.Text;
using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxTests : IDisposable
{
    private readonly OutboxHarness _harness = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Post_returns_while_writer_hangs()
    {
        _harness.Writer.Gate = new TaskCompletionSource();
        await using var outbox = _harness.NewOutbox();
        try
        {
            outbox.Post(EventSamples.Create());
            var flush = outbox.FlushAsync(Ct);
            await Wait.UntilAsync(() => _harness.Writer.Calls == 1);

            outbox.Post(EventSamples.Create());

            Assert.False(flush.IsCompleted);
            Assert.Equal(2, JournalFiles.Lines(_harness.Folder).Count);
            _harness.Writer.Gate.SetResult();
            await flush;
            Assert.Single(_harness.Writer.Stored);
            Assert.Single(JournalFiles.Lines(_harness.Folder));
        }
        finally
        {
            _harness.Writer.Gate.TrySetResult();
        }
    }

    [Fact]
    public async Task Events_survive_restart_of_outbox()
    {
        var first = EventSamples.Create(summary: "one");
        var second = EventSamples.Create(summary: "two");
        var down = new FakeEventWriter { FailBeforeStoring = new TimeoutException("database down") };
        await using (var before = _harness.NewOutbox(writer: down))
        {
            before.Post(first);
            before.Post(second);
        }

        Assert.Empty(down.Stored);
        await using var after = _harness.NewOutbox();
        await after.FlushAsync(Ct);

        Assert.Equal([first, second], _harness.Writer.Stored.OrderBy(e => e.Summary == "one" ? 0 : 1));
        Assert.Empty(JournalFiles.Paths(_harness.Folder));
    }

    [Fact]
    public async Task Lost_answer_after_commit_does_not_duplicate()
    {
        _harness.Writer.FailAfterStoring = new TimeoutException("answer lost");
        await using var outbox = _harness.NewOutbox();
        outbox.Post(EventSamples.Create());

        await outbox.FlushAsync(Ct);
        Assert.False(outbox.Online);
        Assert.Single(JournalFiles.Paths(_harness.Folder));

        _harness.Writer.FailAfterStoring = null;
        await outbox.FlushAsync(Ct);

        Assert.True(outbox.Online);
        Assert.Equal(2, _harness.Writer.Received);
        Assert.Single(_harness.Writer.Stored);
        Assert.Empty(JournalFiles.Paths(_harness.Folder));
    }

    [Fact]
    public async Task Half_written_last_line_is_skipped_and_reported()
    {
        var good = EventSamples.Create();
        Directory.CreateDirectory(_harness.Folder);
        var path = Path.Combine(_harness.Folder, "dead-process-000001.jsonl");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(good) + "\n" + JsonSerializer.Serialize(EventSamples.Create())[..40], Ct);
        await using var outbox = _harness.NewOutbox();

        await outbox.FlushAsync(Ct);

        Assert.Equal(good, Assert.Single(_harness.Writer.Stored));
        Assert.Contains("dead-process-000001.jsonl", Assert.Single(_harness.Problems));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Secrets_never_reach_disk()
    {
        var token = "gh" + "p_" + new string('a', 20) + new string('B', 16);
        var password = "Pass" + "word=hunter2";
        await using var outbox = _harness.NewOutbox();

        outbox.Post(EventSamples.Create(summary: $"token {token}", detail: $"Server=db;User Id=app;{password};Database=x"));

        var text = JournalFiles.Text(_harness.Folder);
        Assert.DoesNotContain(token, text);
        Assert.DoesNotContain("hunter2", text);
        Assert.Contains("entfernt", text);
    }

    [Fact]
    public async Task Detail_is_cut_at_65536_bytes()
    {
        await using var outbox = _harness.NewOutbox();

        outbox.Post(EventSamples.Create(summary: new string('s', 100_000), detail: string.Concat(Enumerable.Repeat("😀", 40_000))));

        var stored = JsonSerializer.Deserialize<FloorEvent>(Assert.Single(JournalFiles.Lines(_harness.Folder)))!;
        Assert.Equal(65536, Encoding.UTF8.GetByteCount(stored.Summary));
        Assert.True(Encoding.UTF8.GetByteCount(stored.Detail!) <= 65536);
        Assert.EndsWith(" [gekürzt]", stored.Detail);
        Assert.EndsWith(" [gekürzt]", stored.Summary);
    }

    [Fact]
    public async Task Redaction_comes_before_the_cut()
    {
        var token = "gh" + "p_" + new string('a', 20) + new string('B', 16);
        await using var outbox = _harness.NewOutbox();

        outbox.Post(EventSamples.Create(detail: new string('x', 65519) + " " + token));

        var text = JournalFiles.Text(_harness.Folder);
        Assert.DoesNotContain("ghp_", text);
        Assert.DoesNotContain("aaaa", text);
    }
}
