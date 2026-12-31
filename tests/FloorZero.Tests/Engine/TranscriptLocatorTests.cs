using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class TranscriptLocatorTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Finds_transcript_in_any_project_folder()
    {
        var transcript = WriteTranscript("C--some-project", "abc-123");
        WriteTranscript("C--other-project", "other");

        Assert.Equal(transcript, TranscriptLocator.Find(_folder.Path, "abc-123"));
    }

    [Fact]
    public void Newest_transcript_wins_when_several_projects_hold_the_id()
    {
        var older = WriteTranscript("old", "abc-123");
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-1));
        var newer = WriteTranscript("new", "abc-123");

        Assert.Equal(newer, TranscriptLocator.Find(_folder.Path, "abc-123"));
    }

    [Fact]
    public void Without_match_returns_null()
    {
        WriteTranscript("project", "abc-123");

        Assert.Null(TranscriptLocator.Find(_folder.Path, "missing"));
    }

    [Fact]
    public void Without_projects_folder_returns_null()
    {
        Assert.Null(TranscriptLocator.Find(_folder.Path, "abc-123"));
    }

    [Theory]
    [InlineData("../abc-123")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("project/abc-123")]
    [InlineData("")]
    [InlineData("C:abc")]
    public void Unsafe_ids_are_rejected(string id)
    {
        WriteTranscript("project", "abc-123");
        File.WriteAllText(Path.Combine(_folder.Path, "abc-123.jsonl"), "");

        Assert.Null(TranscriptLocator.Find(_folder.Path, id));
    }

    [Theory]
    [InlineData("abc.def")]
    [InlineData("abc def")]
    [InlineData("abc~1")]
    public void Ids_with_other_characters_are_rejected_even_when_the_file_exists(string id)
    {
        WriteTranscript("project", id);

        Assert.Null(TranscriptLocator.Find(_folder.Path, id));
    }

    private string WriteTranscript(string project, string id)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_folder.Path, "projects", project)).FullName;
        var path = Path.Combine(directory, $"{id}.jsonl");
        File.WriteAllText(path, "");
        return path;
    }
}
