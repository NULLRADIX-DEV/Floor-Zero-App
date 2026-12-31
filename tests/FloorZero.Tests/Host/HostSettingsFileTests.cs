using System.Text.Json.Nodes;
using FloorZero.Host;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class HostSettingsFileTests : IDisposable
{
    private readonly FloorZeroHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Written_settings_are_read_back()
    {
        var settings = SettingsSamples.Create();

        new HostSettingsFile().Write(settings);
        var read = new HostSettingsFile().Read();

        Assert.NotNull(read);
        Assert.Equivalent(settings, read, strict: true);
        Assert.Equal(Path.Combine(_home.Path, "settings.json"), HostSettingsFile.FilePath);
    }

    [Fact]
    public void Missing_file_reads_as_no_settings() => Assert.Null(new HostSettingsFile().Read());

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("")]
    public void Broken_file_is_an_error_in_german(string content)
    {
        File.WriteAllText(HostSettingsFile.FilePath, content);

        var error = Assert.Throws<HostException>(() => new HostSettingsFile().Read());

        Assert.Contains("settings.json", error.Message);
        Assert.Contains("nicht lesbar", error.Message);
        Assert.Equal(content, File.ReadAllText(HostSettingsFile.FilePath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"Account":null}""")]
    [InlineData("""{"Account":{"Id":"00000000-0000-4000-8000-000000000001","Name":null,"ConfigDirectory":"/accounts/main"}}""")]
    [InlineData("""{"Account":{"Id":"00000000-0000-4000-8000-000000000001","Name":"main"}}""")]
    public void Settings_without_a_whole_account_are_broken(string? changed)
    {
        new HostSettingsFile().Write(SettingsSamples.Create());
        var json = JsonNode.Parse(File.ReadAllText(HostSettingsFile.FilePath))!.AsObject();
        Assert.True(json.Remove("Account"));
        if (changed is not null)
        {
            json["Account"] = JsonNode.Parse(changed)!["Account"]?.DeepClone();
        }

        File.WriteAllText(HostSettingsFile.FilePath, json.ToJsonString());

        Assert.Throws<HostException>(() => new HostSettingsFile().Read());
    }

    [Fact]
    public void Null_entry_in_a_list_is_broken()
    {
        new HostSettingsFile().Write(SettingsSamples.Create() with { AllowedOwners = [null!] });

        Assert.Throws<HostException>(() => new HostSettingsFile().Read());
    }

    [Fact]
    public void File_without_the_names_is_read_with_none_confirmed()
    {
        new HostSettingsFile().Write(SettingsSamples.Create());
        var json = JsonNode.Parse(File.ReadAllText(HostSettingsFile.FilePath))!.AsObject();
        Assert.All(["BlockedServers", "PublishServers", "PublishPrograms"], name => Assert.True(json.Remove(name)));
        File.WriteAllText(HostSettingsFile.FilePath, json.ToJsonString());

        var read = new HostSettingsFile().Read()!;

        Assert.Null(read.BlockedServers);
        Assert.Null(read.PublishServers);
        Assert.Null(read.PublishPrograms);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Null_entry_in_a_list_of_names_is_broken(int list)
    {
        var settings = SettingsSamples.Create();
        new HostSettingsFile().Write(list switch
        {
            0 => settings with { BlockedServers = [null!] },
            1 => settings with { PublishServers = [null!] },
            _ => settings with { PublishPrograms = [null!] },
        });

        Assert.Throws<HostException>(() => new HostSettingsFile().Read());
    }

    [Fact]
    public void Settings_survive_a_stop_while_writing()
    {
        new HostSettingsFile().Write(SettingsSamples.Create("first"));
        var stopped = new HostSettingsFile(path => new FaultyFileStream(path, () => new IOException("stopped")));

        var error = Assert.Throws<IOException>(() => stopped.Write(SettingsSamples.Create("second")));
        Assert.Equal("stopped", error.Message);
        File.WriteAllText(HostSettingsFile.FilePath + ".left.tmp", "{ \"half");

        Assert.Equal("first", new HostSettingsFile().Read()!.Committer.Name);
    }

    [Fact]
    public void Failed_write_leaves_no_temporary_file()
    {
        var stopped = new HostSettingsFile(path => new FaultyFileStream(path, () => new IOException("stopped")));

        Assert.Throws<IOException>(() => stopped.Write(SettingsSamples.Create()));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
    }
}
