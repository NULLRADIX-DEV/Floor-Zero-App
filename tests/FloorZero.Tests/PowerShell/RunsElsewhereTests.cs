using FloorZero.PowerShell;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.PowerShell;

public sealed class RunsElsewhereTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("ssh web1 ls")]
    [InlineData("plink web1 ls")]
    [InlineData("sftp web1")]
    [InlineData("& 'C:\\Windows\\System32\\OpenSSH\\ssh.exe' web1 ls")]
    [InlineData("docker exec box ls")]
    [InlineData("podman exec box ls")]
    [InlineData("docker container exec box ls")]
    [InlineData("docker compose exec web ls")]
    [InlineData("docker-compose exec web ls")]
    [InlineData("docker run alpine sh -c ls")]
    [InlineData("docker run --entrypoint=/bin/sh alpine x")]
    [InlineData("docker compose run web bash")]
    [InlineData("docker create alpine sh")]
    [InlineData("wsl ls")]
    [InlineData("kubectl exec pod -- ls")]
    [InlineData("kubectl run x --image=alpine")]
    [InlineData("oc exec pod ls")]
    [InlineData("vagrant ssh")]
    [InlineData("gh codespace ssh")]
    [InlineData("az vm run-command invoke")]
    [InlineData("aws ssm send-command")]
    [InlineData("gcloud compute ssh box")]
    [InlineData("psexec \\\\box cmd")]
    [InlineData("Enter-PSSession web1")]
    [InlineData("Invoke-Command -ComputerName web1 -ScriptBlock { ls }")]
    [InlineData("conhost pwsh")]
    [InlineData("wt pwsh")]
    [InlineData("explorer t.bat")]
    [InlineData("rtk ssh web1 ls")]
    [InlineData("rtk proxy ssh web1 ls")]
    [InlineData("rtk docker exec box ls")]
    [InlineData("rtk kubectl exec pod -- ls")]
    [InlineData("timeout 5 ssh web1 ls")]
    public void Command_for_another_place_never_stands(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.NotEmpty(reading.EachTime.Concat(reading.NoKind));
    }

    [Theory]
    [InlineData("docker ps")]
    [InlineData("docker run alpine echo hi")]
    [InlineData("kubectl get pods")]
    [InlineData("gh codespace list")]
    [InlineData("npx eslint a.ts")]
    [InlineData("git add a.ps1")]
    [InlineData("rtk docker ps")]
    [InlineData("dotnet run --project app")]
    public void Command_that_stays_here_still_has_a_kind(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.Empty(reading.EachTime.Concat(reading.NoKind));
        Assert.Single(reading.Kinds);
    }

    [Theory]
    [InlineData("ssh web1 docker volume rm data")]
    [InlineData("docker exec box git push --force origin main")]
    public void Rules_still_see_what_is_sent_there(string text) => Assert.Equal("delete", _world.Decide("PowerShell", text).Rule);
}
