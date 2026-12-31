using System.Diagnostics;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardPathTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string Folder(string name) => Path.Combine(_folder.Path, name);

    [Fact]
    public void Path_that_does_not_exist_yet_is_inside()
    {
        Assert.True(GuardPath.IsInside(Folder("a/b/c/new.txt"), Folder("a")));
        Assert.True(GuardPath.IsInside(Folder("a"), Folder("a")));
        Assert.False(GuardPath.IsInside(Folder("a"), Folder("a"), includeFolderItself: false));
    }

    [Fact]
    public void Dot_dot_leaves_the_folder() =>
        Assert.False(GuardPath.IsInside(Folder("a/../b/x.txt"), Folder("a")));

    [Fact]
    public void Folder_with_same_prefix_is_not_inside()
    {
        Assert.False(GuardPath.IsInside(Folder("work2/x"), Folder("work")));
        Assert.True(GuardPath.IsInside(Folder("..hidden/x"), Folder("..hidden")));
    }

    [Fact]
    public void Relative_path_uses_the_base_directory()
    {
        Assert.Equal(Path.Combine(Folder("a"), "b"), GuardPath.Normalize("b", Folder("a")));
        Assert.Equal(Path.Combine(Folder("b")), GuardPath.Normalize("../b", Folder("a")));
    }

    [Fact]
    public void Name_that_cannot_exist_fails_closed() =>
        Assert.Throws<ArgumentException>(() => GuardPath.IsInside(Folder("a/b\0c"), Folder("a")));

    [Fact]
    public void Link_in_the_folder_leads_outside()
    {
        var target = Folder("elsewhere");
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(Folder("a"));
        Link(Folder("a/link"), target);

        Assert.False(GuardPath.IsInside(Folder("a/link/x.txt"), Folder("a")));
        Assert.True(GuardPath.IsInside(Folder("a/link/x.txt"), target));
    }

    [Fact]
    public void Link_chain_is_followed()
    {
        var target = Folder("elsewhere");
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(Folder("a"));
        Link(Folder("a/two"), target);
        Link(Folder("a/one"), Folder("a/two"));

        Assert.True(GuardPath.IsInside(Folder("a/one/x.txt"), target));
    }

    [Fact]
    public void Link_loop_fails_closed()
    {
        Directory.CreateDirectory(Folder("a"));
        Link(Folder("a/one"), Folder("a/two"));
        Link(Folder("a/two"), Folder("a/one"));

        Assert.Throws<IOException>(() => GuardPath.Resolve(Folder("a/one/x")));
    }

    [Fact]
    public void Case_matters_only_on_linux()
    {
        var sameCase = GuardPath.IsInside(Folder("A/x"), Folder("a"));

        Assert.Equal(OperatingSystem.IsWindows(), sameCase);
    }

    [Fact]
    public void Extended_prefix_is_removed()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.True(GuardPath.IsInside(@"\\?\" + Folder("a/x.txt"), Folder("a")));
        Assert.False(GuardPath.IsInside(@"\\?\" + Folder("b/x.txt"), Folder("a")));
        Assert.True(GuardPath.IsInside("//?/" + Folder("a/x.txt").Replace('\\', '/'), Folder("a")));
    }

    [Fact]
    public void Other_drive_is_outside()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.False(GuardPath.IsInside(@"D:\a\x", @"C:\a"));
    }

    private static void Link(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            Assert.SkipUnless(OperatingSystem.IsWindows() && Directory.Exists(target), "Symbolic links are not allowed here");
        }

        using var junction = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        junction.WaitForExit();
        Assert.SkipUnless(junction.ExitCode == 0, "Links cannot be created here");
    }
}
