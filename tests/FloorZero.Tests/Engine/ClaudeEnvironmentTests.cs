using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeEnvironmentTests
{
    private static readonly ClaudeLaunch Launch = new("claude", "work", "haiku", "guard");

    [Fact]
    public void Git_identity_and_git_folder_of_the_host_are_not_inherited()
    {
        var environment = new Dictionary<string, string?>
        {
            ["GIT_AUTHOR_NAME"] = "Host Person",
            ["GIT_AUTHOR_EMAIL"] = "person@example.org",
            ["git_committer_name"] = "Host Person",
            ["GIT_COMMITTER_DATE"] = "2020-01-01",
            ["GIT_DIR"] = "elsewhere",
            ["GIT_WORK_TREE"] = "elsewhere",
            ["GIT_INDEX_FILE"] = "elsewhere",
            ["GIT_COMMON_DIR"] = "elsewhere",
            ["GIT_SSH"] = "kept",
        };

        ClaudeEnvironment.Apply(environment, Launch);

        Assert.Equal(["GIT_SSH"], environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Short_values_of_the_environment_are_no_secrets_but_the_api_key_always_is()
    {
        var launch = Launch with
        {
            ApiKey = "short",
            Environment = new Dictionary<string, string>
            {
                ["MAX_OUTPUT_TOKENS"] = "32000",
                ["SERVICE_TOKEN"] = new('a', 16),
                ["SERVICE_KEY"] = new('b', 15),
            },
        };

        var inherited = new Dictionary<string, string?> { ["OTHER_API_KEY"] = new('c', 16), ["OTHER_TOKEN"] = new('d', 15), ["PLAIN"] = new('e', 16) };

        Assert.Equal([new string('a', 16), new string('c', 16), "short"], ClaudeEnvironment.SecretValues(launch, inherited, 16));
    }
}
