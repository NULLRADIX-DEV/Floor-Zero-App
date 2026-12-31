using FloorZero.Host;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class GuardProgramFileTests : IDisposable
{
    private static readonly string Name = Path.GetFileName(GuardProgram.Path);

    private readonly TempFolder _folder = new();
    private readonly string? _originalPath = Environment.GetEnvironmentVariable("PATH");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("PATH", _originalPath);
        _folder.Dispose();
    }

    [Fact]
    public void Guard_program_is_found_beside_the_host_only()
    {
        var host = Directory.CreateDirectory(Path.Combine(_folder.Path, "host")).FullName;
        var elsewhere = Directory.CreateDirectory(Path.Combine(_folder.Path, "elsewhere")).FullName;
        File.WriteAllText(Path.Combine(elsewhere, Name), "");
        Environment.SetEnvironmentVariable("PATH", elsewhere);

        var error = Assert.Throws<HostException>(() => GuardProgramFile.Find(host));
        Assert.Contains(Name, error.Message);

        File.WriteAllText(Path.Combine(host, Name), "");
        Assert.Equal(Path.Combine(host, Name), GuardProgramFile.Find(host));
    }

    [Fact]
    public void Reader_program_is_found_beside_the_host_only()
    {
        var name = Path.GetFileName(PowerShellProgram.Path);
        var host = Directory.CreateDirectory(Path.Combine(_folder.Path, "host")).FullName;
        var elsewhere = Directory.CreateDirectory(Path.Combine(_folder.Path, "elsewhere")).FullName;
        File.WriteAllText(Path.Combine(elsewhere, name), "");
        Environment.SetEnvironmentVariable("PATH", elsewhere);

        var error = Assert.Throws<HostException>(() => GuardProgramFile.FindReader(host));
        Assert.Contains(name, error.Message);

        File.WriteAllText(Path.Combine(host, name), "");
        Assert.Equal(Path.Combine(host, name), GuardProgramFile.FindReader(host));
    }

    [Theory]
    [InlineData("FloorZero.PowerShell")]
    [InlineData("System.Management.Automation")]
    public void Build_of_the_host_brings_the_reader_along(string library)
    {
        var dependencies = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "floorzero.deps.json"));

        Assert.Contains(library, dependencies);
    }

    [Fact]
    public void Build_of_the_host_brings_the_guard_along()
    {
        var dependencies = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "floorzero.deps.json"));

        Assert.Contains("FloorZero.Guard", dependencies);
    }

    [Fact]
    public void Current_folder_does_not_count()
    {
        var before = Environment.CurrentDirectory;
        Environment.CurrentDirectory = _folder.Path;
        try
        {
            Assert.Equal(Path.Combine(AppContext.BaseDirectory, Name), GuardProgramFile.Find());
        }
        finally
        {
            Environment.CurrentDirectory = before;
        }
    }
}
