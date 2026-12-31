using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeExecutableTests
{
    [Theory]
    [InlineData("claude.cmd")]
    [InlineData("C:\\tools\\claude.bat")]
    [InlineData("claude.CMD")]
    [InlineData("claude.Bat")]
    [InlineData("claude.cmd.")]
    [InlineData("claude.cmd ")]
    [InlineData("claude.exe.")]
    [InlineData("claude.exe ")]
    [InlineData("claude")]
    public void Windows_accepts_only_exe(string executable)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe exists only on Windows");

        var exception = Assert.Throws<ArgumentException>(() => ClaudeStartInfo.Create(new ClaudeLaunch(executable, ".", "haiku", GuardProgram.Path)));

        Assert.Contains(".exe", exception.Message);
    }

    [Theory]
    [InlineData("claude.exe")]
    [InlineData("C:\\tools\\CLAUDE.EXE")]
    public void Windows_accepts_exe_in_any_letter_case(string executable)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe exists only on Windows");

        Assert.Equal(executable, ClaudeStartInfo.Create(new ClaudeLaunch(executable, ".", "haiku", GuardProgram.Path)).FileName);
    }
}
