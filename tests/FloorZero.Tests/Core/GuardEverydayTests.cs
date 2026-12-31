using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardEverydayTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("dropdb shop")]
    [InlineData("dropdb -h db -U admin \"$NAME\"")]
    [InlineData("docker exec db dropdb shop")]
    [InlineData("ssh host \"sudo -u postgres dropdb shop\"")]
    public void Dropping_a_database_asks_the_ceo(string command) => GuardAssert.Rule(_world, "Bash", command, "delete");

    [Theory]
    [InlineData("ssh host uptime < /dev/null")]
    [InlineData("timeout 10 ssh host uptime < /dev/null")]
    [InlineData("nohup ssh host \"ls /srv\" < /dev/null > a.log 2>&1 &")]
    public void Ssh_without_input_passes(string command) => GuardAssert.Rule(_world, "Bash", command, "default");

    [Theory]
    [InlineData("docker run alpine ls {root}")]
    [InlineData("docker exec app find {root} -name x")]
    [InlineData("docker compose exec app du -sh {root}")]
    public void A_folder_listed_inside_a_container_passes(string command) => GuardAssert.Rule(_world, "Bash", command, "default");

    [Theory]
    [InlineData("docker run alpine ls {blocked}", "blocked")]
    [InlineData("docker run -v {root}:/x alpine ls /x", "blocked")]
    [InlineData("docker run alpine docker run -v {root}:/x alpine ls /x", "blocked")]
    [InlineData("docker run alpine nohup docker run -v {root}:/x alpine ls /x", "blocked")]
    [InlineData("docker exec app tee {protected}/a", "guard")]
    public void Mounts_and_named_folders_around_a_container_are_stopped(string command, string rule) => GuardAssert.Rule(_world, "Bash", command, rule);

    [Theory]
    [InlineData("curl --trace {protected}/a https://example.org")]
    [InlineData("curl --trace-ascii={protected}/a https://example.org")]
    [InlineData("curl --etag-save {protected}/a https://example.org")]
    [InlineData("curl --stderr {protected}/a https://example.org")]
    [InlineData("curl --libcurl {protected}/a https://example.org")]
    [InlineData("uniq a.txt {protected}/a")]
    [InlineData("uniq -c -f 2 a.txt {protected}/a")]
    public void Writing_into_the_protected_folder_is_stopped(string command) => GuardAssert.Rule(_world, "Bash", command, "guard");

    [Theory]
    [InlineData("curl --trace trace.log https://example.org")]
    [InlineData("uniq {protected}/a")]
    [InlineData("uniq -c {protected}/a out.txt")]
    public void Reading_stays_free(string command) => GuardAssert.Rule(_world, "Bash", command, "default");
}
