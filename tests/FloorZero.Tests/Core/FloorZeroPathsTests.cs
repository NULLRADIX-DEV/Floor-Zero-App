using FloorZero.Core;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

[Collection(typeof(EnvironmentCollection))]
public sealed class FloorZeroPathsTests : IDisposable
{
    private const string HomeVariable = "FLOORZERO_HOME";

    private readonly string? _originalHome = Environment.GetEnvironmentVariable(HomeVariable);

    public void Dispose() => Environment.SetEnvironmentVariable(HomeVariable, _originalHome);

    [Fact]
    public void Home_uses_environment_variable()
    {
        using var folder = new TempFolder();
        Environment.SetEnvironmentVariable(HomeVariable, folder.Path);

        Assert.Equal(folder.Path, FloorZeroPaths.Home);
    }

    [Fact]
    public void Relative_home_becomes_absolute()
    {
        Environment.SetEnvironmentVariable(HomeVariable, "relative-home");

        Assert.Equal(Path.Combine(Environment.CurrentDirectory, "relative-home"), FloorZeroPaths.Home);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Home_defaults_to_local_app_data(string? home)
    {
        Environment.SetEnvironmentVariable(HomeVariable, home);
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);

        Assert.Equal(Path.Combine(localAppData, "FloorZero"), FloorZeroPaths.Home);
        Assert.True(Path.IsPathFullyQualified(FloorZeroPaths.Home));
    }

    [Fact]
    public void Subfolders_live_under_home()
    {
        using var folder = new TempFolder();
        Environment.SetEnvironmentVariable(HomeVariable, folder.Path);

        Assert.Equal(Path.Combine(folder.Path, "Worktrees"), FloorZeroPaths.Worktrees);
        Assert.Equal(Path.Combine(folder.Path, "Outbox"), FloorZeroPaths.Outbox);
        Assert.Equal(Path.Combine(folder.Path, "Accounts"), FloorZeroPaths.Accounts);
        Assert.Equal(Path.Combine(folder.Path, "Sessions"), FloorZeroPaths.Sessions);
    }
}
