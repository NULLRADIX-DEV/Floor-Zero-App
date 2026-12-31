using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class OutboxJournalTests : IDisposable
{
    private readonly OutboxHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public void Own_current_file_is_never_listed()
    {
        using var journal = _harness.NewJournal();

        journal.Append(EventSamples.Create());
        Assert.Empty(journal.Pending());

        journal.Seal();
        Assert.Single(journal.Pending());
    }

    [Fact]
    public void File_created_while_the_folder_is_listed_is_not_listed()
    {
        Directory.CreateDirectory(_harness.Folder);
        OutboxJournal? created = null;
        using var journal = created = _harness.NewJournal(JournalAccess.Disk with
        {
            List = (folder, pattern) =>
            {
                created!.Append(EventSamples.Create());
                return Directory.GetFiles(folder, pattern);
            },
        });

        Assert.Empty(journal.Pending());
    }

    [Fact]
    public void Failed_append_leaves_no_torn_file_open()
    {
        Exception? fault = null;
        using var journal = _harness.NewJournal(JournalAccess.Disk with
        {
            Create = path => new FaultyFileStream(path, () => fault),
        });
        journal.Append(EventSamples.Create(summary: "before"));
        fault = new IOException("disk full");
        Assert.Throws<IOException>(() => journal.Append(EventSamples.Create(summary: "torn")));
        fault = null;

        journal.Append(EventSamples.Create(summary: "after"));
        journal.Seal();

        var files = JournalFiles.Paths(_harness.Folder);
        Assert.Equal(2, files.Count);
        Assert.Equal(1, JournalFiles.Lines(_harness.Folder).Count(line => line.Contains("after")));
        Assert.DoesNotContain(files.Select(File.ReadAllText), text => text.Contains("before") && text.Contains("after"));
    }

    [Fact]
    public void File_removed_right_after_creation_is_replaced()
    {
        var removed = false;
        using var journal = _harness.NewJournal(JournalAccess.Disk with
        {
            Create = path =>
            {
                // Delete sharing lets Windows remove an open file as Linux does
                var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read | FileShare.Delete, 0);
                if (!removed)
                {
                    removed = true;
                    File.Delete(path);
                }

                return stream;
            },
        });

        journal.Append(EventSamples.Create());

        Assert.Single(JournalFiles.Lines(_harness.Folder));
    }
}
