using System.Reflection;
using System.Text.Json;

namespace FloorZero.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void Core_references_no_infrastructure()
    {
        var references = Assembly.Load("FloorZero.Core").GetReferencedAssemblies().Select(reference => reference.Name!);

        Assert.All(references, name => Assert.True(
            name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("netstandard", StringComparison.Ordinal),
            $"FloorZero.Core references {name}"));
    }

    [Theory]
    [InlineData("FloorZero.Core")]
    [InlineData("FloorZero.Data")]
    [InlineData("FloorZero.Engine")]
    [InlineData("floorzero")]
    [InlineData("FloorZero.Guard")]
    public void Only_the_reader_references_powershell(string assembly)
    {
        var references = Assembly.Load(assembly).GetReferencedAssemblies().Select(reference => reference.Name!);

        Assert.DoesNotContain("System.Management.Automation", references);
    }

    // The host is a web program and leaves out what its framework brings, the reader has to agree
    [Fact]
    public void Every_library_of_the_reader_lies_beside_it()
    {
        using var dependencies = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FloorZero.PowerShell.deps.json")));
        var target = dependencies.RootElement.GetProperty("runtimeTarget").GetProperty("name").GetString()!;
        var system = OperatingSystem.IsWindows() ? "win" : "unix";

        var missing = dependencies.RootElement.GetProperty("targets").GetProperty(target).EnumerateObject()
            .SelectMany(library => Assets(library.Value, "runtime").Select(asset => Path.GetFileName(asset.Name))
                .Concat(Assets(library.Value, "runtimeTargets").Where(asset => asset.Value.GetProperty("rid").GetString() == system).Select(asset => asset.Name)))
            .Where(file => !File.Exists(Path.Combine(AppContext.BaseDirectory, file)));

        Assert.Empty(missing);
    }

    private static IEnumerable<JsonProperty> Assets(JsonElement library, string group) =>
        library.TryGetProperty(group, out var assets) ? assets.EnumerateObject() : [];

    [Fact]
    public void Guard_references_no_project()
    {
        var dependencyFile = Path.Combine(AppContext.BaseDirectory, "FloorZero.Guard.deps.json");
        using var dependencies = JsonDocument.Parse(File.ReadAllText(dependencyFile));

        var libraries = dependencies.RootElement.GetProperty("libraries").EnumerateObject().Select(library => library.Name);

        Assert.StartsWith("FloorZero.Guard/", Assert.Single(libraries));
    }
}
