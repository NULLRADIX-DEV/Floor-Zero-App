using FloorZero.Core.Repos;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class RepoEntryTests
{
    [Theory]
    [InlineData("https://github.com/octo/secret", "github.com/octo/secret")]
    [InlineData("github.com/octo/secret.git", "github.com/octo/secret")]
    [InlineData("git@github.com:octo/secret.git", "github.com/octo/secret")]
    [InlineData("octo/secret", "github.com/octo/secret")]
    [InlineData("GitHub.com/Octo", "github.com/octo")]
    [InlineData("github.com", "github.com")]
    [InlineData("github.com:443", "github.com")]
    [InlineData("github.com:443/octo/secret", "github.com/octo/secret")]
    [InlineData("git.corp.example/team", "git.corp.example/team")]
    public void Understands_address_notations(string text, string key) =>
        Assert.Equal(key, RepoEntry.Parse(text)?.Address?.Key);

    [Theory]
    [InlineData("")]
    [InlineData("octo")]
    [InlineData("ssh://github.com/a@[x]/b")]
    [InlineData("https://u[@github.com/octo")]
    public void Does_not_understand_the_rest(string text) =>
        Assert.Null(RepoEntry.Parse(text));

    [Fact]
    public void Folder_contains_itself_and_everything_below_but_not_siblings()
    {
        using var temp = new TempFolder();
        var entry = RepoEntry.Parse(temp.Path)!;

        Assert.True(entry.Contains(temp.Path));
        Assert.True(entry.Contains(Path.Combine(temp.Path, "a", "b")));
        Assert.False(entry.Contains(temp.Path + "-x"));
        Assert.False(entry.Contains(Path.GetDirectoryName(temp.Path)!));
    }

    [Fact]
    public void Root_folder_contains_everything_on_it()
    {
        using var temp = new TempFolder();
        var entry = RepoEntry.Parse(Path.GetPathRoot(temp.Path)!)!;

        Assert.True(entry.Contains(temp.Path));
    }

    [Fact]
    public void Folder_releases_only_the_repo_whose_git_folder_it_holds()
    {
        using var temp = new TempFolder();
        var entry = RepoEntry.Parse(temp.Path)!;

        Assert.True(entry.IsRepositoryOf(Path.Combine(temp.Path, ".git") + Path.DirectorySeparatorChar));
        Assert.True(entry.IsRepositoryOf(temp.Path));
        Assert.False(entry.IsRepositoryOf(Path.Combine(temp.Path, "a", ".git")));
        Assert.False(entry.IsRepositoryOf(Path.Combine(Path.GetDirectoryName(temp.Path)!, "other", ".git")));
    }

    [Fact]
    public void Host_without_a_dot_and_with_a_port_blocks_the_host_but_releases_nothing()
    {
        Assert.Equal("blocked", RepoEntry.Parse("blocked:8443/app", block: true)?.Address?.Key);
        Assert.Null(RepoEntry.Parse("blocked:8443/app"));
    }

    [Fact]
    public void Folder_entry_that_is_a_link_also_covers_its_real_folder()
    {
        using var temp = new TempFolder();
        var real = Directory.CreateDirectory(Path.Combine(temp.Path, "real")).FullName;
        var link = Path.Combine(temp.Path, "link");
        DirectoryLink.Create(link, real);
        var entry = RepoEntry.Parse(link)!;

        Assert.True(entry.Contains(Path.Combine(real, "repo")));
        Assert.True(entry.IsRepositoryOf(Path.Combine(real, ".git")));
    }

    [Fact]
    public void Folder_entry_covers_a_path_given_through_a_link()
    {
        using var temp = new TempFolder();
        var real = Directory.CreateDirectory(Path.Combine(temp.Path, "real")).FullName;
        var link = Path.Combine(temp.Path, "link");
        DirectoryLink.Create(link, real);
        var entry = RepoEntry.Parse(real)!;

        Assert.True(entry.Contains(Path.Combine(link, "repo")));
    }

    [Fact]
    public void User_and_numeric_path_on_a_dotted_host_is_scp_not_a_port()
    {
        Assert.Equal("github.com/1234/app", RepoEntry.Parse("git@github.com:1234/app", block: true)?.Address?.Key);
        Assert.Equal("github.com/1234/app", RepoEntry.Parse("git@github.com:1234/app")?.Address?.Key);
        Assert.Equal("blocked", RepoEntry.Parse("user@blocked:8443/app", block: true)?.Address?.Key);
    }
}
