namespace FloorZero.Tests.Support;

public static class TestRemote
{
    public static async Task AddAsync(string repo, string parent, string name = "origin")
    {
        var bare = Path.Combine(parent, $"{name}.git");
        await TestRepo.RunAsync(parent, "init", "--bare", "-b", "main", bare);
        await TestRepo.RunAsync(repo, "remote", "add", name, bare);
        await TestRepo.RunAsync(repo, "push", name, "main");
    }
}
