using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Core;

public sealed class ShellPathTests
{
    [Theory]
    [InlineData(@"\\", PathKind.NoFile)]
    [InlineData("//p:Version=1.2.3", PathKind.NoFile)]
    [InlineData("//src:all", PathKind.NoFile)]
    [InlineData("//server/share/x", PathKind.Network)]
    [InlineData(@"\\server\share\x", PathKind.Network)]
    public void Option_like_text_is_no_file_and_network_paths_stay_stopped(string text, PathKind expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal(expected, ShellPath.Resolve(text, null).Kind);
    }

    [Theory]
    [InlineData("/dev/null", PathKind.NoFile)]
    [InlineData("/dev/../etc/x", PathKind.Path)]
    [InlineData("/dev/a/../../etc/x", PathKind.Path)]
    [InlineData("/tmp/a/../b.txt", PathKind.Path)]
    public void Path_leaving_dev_or_tmp_through_dotdot_is_read_as_a_path(string text, PathKind expected)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Linux only");

        Assert.Equal(expected, ShellPath.Resolve(text, "/work").Kind);
    }

    [Theory]
    [InlineData("/dev/../c/x")]
    [InlineData("/tmp/../c/x")]
    [InlineData("/dev/a/../../c/x")]
    public void Path_leaving_dev_or_tmp_through_dotdot_is_unclear_on_windows(string text)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal(PathKind.Network, ShellPath.Resolve(text, null).Kind);
    }

    [Theory]
    [InlineData("/dev/null")]
    [InlineData("/tmp/foo")]
    [InlineData("/tmp/a/../b.txt")]
    public void Path_staying_in_dev_or_tmp_is_no_stop_on_windows(string text)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.NotEqual(PathKind.Network, ShellPath.Resolve(text, null).Kind);
    }

    [Theory]
    [InlineData(@"\x\a.txt", @"C:\work\sub", @"C:\x\a.txt")]
    [InlineData(@"\a.txt", @"D:\work", @"D:\a.txt")]
    public void Rooted_path_without_drive_uses_the_drive_of_the_folder(string text, string folder, string expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal(new PathResult(PathKind.Path, expected), ShellPath.Resolve(text, folder));
    }

    [Theory]
    [InlineData(@"\a\b.txt:s")]
    [InlineData(@"\a\settings.json::$DATA")]
    public void Stream_behind_a_rooted_path_is_denied(string text)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal(PathKind.Denied, ShellPath.Resolve(text, @"C:\work").Kind);
    }
}
