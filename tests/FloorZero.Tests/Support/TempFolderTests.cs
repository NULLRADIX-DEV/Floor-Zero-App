namespace FloorZero.Tests.Support;

public sealed class TempFolderTests
{
    [Fact]
    public void Dispose_survives_a_link_loop()
    {
        var temp = new TempFolder();
        var first = Path.Combine(temp.Path, "a");
        var second = Path.Combine(temp.Path, "b");
        Directory.CreateDirectory(second);
        DirectoryLink.Create(first, second);
        Directory.Delete(second);
        DirectoryLink.Create(second, first);

        temp.Dispose();

        Assert.False(Directory.Exists(temp.Path));
    }

    [Fact]
    public void Dispose_leaves_the_target_of_a_link_alone()
    {
        var outside = Directory.CreateTempSubdirectory("floorzero-outside-").FullName;
        var guarded = Path.Combine(outside, "guarded.txt");
        File.WriteAllText(guarded, "keep");
        File.SetAttributes(guarded, FileAttributes.ReadOnly);
        var temp = new TempFolder();
        DirectoryLink.Create(Path.Combine(temp.Path, "out"), outside);

        try
        {
            temp.Dispose();

            Assert.False(Directory.Exists(temp.Path));
            Assert.True(File.Exists(guarded));
            Assert.True(File.GetAttributes(guarded).HasFlag(FileAttributes.ReadOnly));
        }
        finally
        {
            File.SetAttributes(guarded, FileAttributes.Normal);
            Directory.Delete(outside, recursive: true);
        }
    }
}
