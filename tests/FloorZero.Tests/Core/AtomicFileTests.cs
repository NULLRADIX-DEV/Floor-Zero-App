using FloorZero.Core;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class AtomicFileTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Next_write_removes_what_a_stopped_one_left()
    {
        var path = Path.Combine(_folder.Path, "value.json");
        var left = path + ".0123.tmp";
        var other = Path.Combine(_folder.Path, "other.json.0123.tmp");
        File.WriteAllText(left, "half");
        File.WriteAllText(other, "half");

        AtomicFile.Write(path, "whole"u8);

        Assert.False(File.Exists(left));
        Assert.True(File.Exists(other));
        Assert.Equal("whole", File.ReadAllText(path));
    }
}
