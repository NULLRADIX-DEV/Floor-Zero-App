using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardElsewhereTests : IDisposable
{
    private const string Text = "In dieser Rolle änderst du nichts auf anderen Rechnern oder Diensten. Brauchst du das, frag mit blocked.";

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("ssh host \"rm a\"")]
    [InlineData("ssh host")]
    [InlineData("mosh host")]
    [InlineData("plink host")]
    [InlineData("autossh host")]
    [InlineData("sshpass -p x ssh host ls")]
    [InlineData("tailscale ssh host")]
    [InlineData("vagrant ssh")]
    [InlineData("winrs -r:host dir")]
    [InlineData("psexec \\\\\\\\host cmd")]
    [InlineData("scp a.txt host:/a")]
    [InlineData("scp host:/a src/a.cs")]
    [InlineData("sftp host")]
    [InlineData("pscp a.txt host:/a")]
    [InlineData("rsync -a src/ host:/srv/")]
    [InlineData("rsync -a host:/srv/ {temp}x/")]
    [InlineData("docker exec box rm a")]
    [InlineData("docker compose exec web ls")]
    [InlineData("docker compose run web ls")]
    [InlineData("docker run --rm alpine ls")]
    [InlineData("docker run -v \"$PWD:/w\" alpine touch /w/a")]
    [InlineData("docker cp box:/a {temp}a")]
    [InlineData("docker compose up -d")]
    [InlineData("docker compose down")]
    [InlineData("docker rm box")]
    [InlineData("docker stop box")]
    [InlineData("docker push acme/x")]
    [InlineData("docker build -o . .")]
    [InlineData("docker buildx build --push .")]
    [InlineData("docker -H tcp://host:2375 ps")]
    [InlineData("docker --context prod ps")]
    [InlineData("podman run alpine ls")]
    [InlineData("nerdctl run alpine")]
    [InlineData("lxc exec box -- ls")]
    [InlineData("machinectl shell box")]
    [InlineData("nsenter -t 1 -m ls")]
    [InlineData("kubectl get pods")]
    [InlineData("kubectl delete pod a")]
    [InlineData("oc delete pod a")]
    [InlineData("helm upgrade a b")]
    [InlineData("terraform apply")]
    [InlineData("ansible all -m ping")]
    [InlineData("ansible-playbook a.yml")]
    [InlineData("az vm run-command invoke")]
    [InlineData("aws ssm send-command")]
    [InlineData("gcloud compute ssh host")]
    [InlineData("fly ssh console")]
    [InlineData("heroku run bash")]
    [InlineData("at now -f a.sh")]
    [InlineData("crontab a.txt")]
    [InlineData("schtasks /create /tn x")]
    [InlineData("systemd-run ls")]
    [InlineData("systemctl -H host restart x")]
    [InlineData("nc host 80")]
    [InlineData("socat - TCP:host:80")]
    [InlineData("telnet host")]
    [InlineData("echo x | xargs ssh host")]
    [InlineData("find . -exec ssh host ls {} +")]
    [InlineData("bash -c 'ssh host ls'")]
    [InlineData("npm publish")]
    [InlineData("pnpm publish")]
    [InlineData("yarn publish")]
    [InlineData("yarn npm publish")]
    [InlineData("dotnet nuget push a.nupkg")]
    [InlineData("nuget push a.nupkg")]
    [InlineData("cargo publish")]
    [InlineData("twine upload dist/a")]
    [InlineData("gem push a.gem")]
    [InlineData("mysql -e \"select 1\"")]
    [InlineData("mariadb -u root")]
    [InlineData("psql -c \"select 1\"")]
    [InlineData("redis-cli set a b")]
    [InlineData("sqlite3 a.db \"delete from t\"")]
    [InlineData("mongosh --eval x")]
    [InlineData("curl -X POST https://example.org/a")]
    [InlineData("curl -X DELETE https://example.org/a")]
    [InlineData("curl -T a.txt https://example.org/a")]
    [InlineData("curl -d a=1 https://example.org/a")]
    [InlineData("curl --json {} https://example.org/a")]
    [InlineData("curl -F f=@a.txt https://example.org/a")]
    [InlineData("curl -d a=1 http://localhost.example.org/a")]
    [InlineData("curl -d a=1 http://localhost@example.org/a")]
    [InlineData("curl -d a=1 http://localhost:5000/a https://example.org/a")]
    [InlineData("curl -d a=1 \"$URL\"")]
    [InlineData("curl -d a=1 --proxy http://example.org:8080 http://localhost/a")]
    [InlineData("curl -d a=1 --connect-to localhost:80:example.org:80 http://localhost/a")]
    [InlineData("curl -K conf.txt http://localhost/a")]
    [InlineData("wget --post-data a=1 https://example.org/a")]
    [InlineData("wget --method=PUT https://example.org/a")]
    public void Read_only_role_cannot_act_elsewhere(string command)
    {
        var decision = Decide("Bash", command);

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.Contains(decision.Rule, (string[])["readonly", "unclear", "delete"]);
    }

    [Theory]
    [InlineData("ssh host ls")]
    [InlineData("docker exec box ls")]
    [InlineData("npm publish")]
    [InlineData("psql -c \"select 1\"")]
    [InlineData("curl -d a=1 https://example.org/a")]
    [InlineData("kubectl apply -f a.yml")]
    public void The_way_out_is_named(string command) => Assert.Equal(("readonly", Text), (Decide("Bash", command).Rule, Decide("Bash", command).Reason));

    [Theory]
    [InlineData("docker ps")]
    [InlineData("docker logs box")]
    [InlineData("docker images")]
    [InlineData("docker inspect box")]
    [InlineData("docker version")]
    [InlineData("docker info")]
    [InlineData("docker top box")]
    [InlineData("docker stats --no-stream")]
    [InlineData("docker port box")]
    [InlineData("docker diff box")]
    [InlineData("docker container ls")]
    [InlineData("docker image ls")]
    [InlineData("docker volume inspect v")]
    [InlineData("docker --version")]
    [InlineData("docker compose ps")]
    [InlineData("docker compose logs web")]
    [InlineData("docker compose config")]
    [InlineData("docker compose images")]
    [InlineData("curl https://example.org/a")]
    [InlineData("curl -s -I https://example.org/a")]
    [InlineData("curl -G -d q=x https://example.org/search")]
    [InlineData("curl -X GET https://example.org/a")]
    [InlineData("curl -X POST http://localhost:5000/a")]
    [InlineData("curl -d a=1 http://127.0.0.1/a")]
    [InlineData("curl -sX DELETE \"http://[::1]:8080/a\"")]
    [InlineData("curl --retry 3 --connect-timeout 5 -d a=1 http://localhost/a")]
    [InlineData("curl -d a=1 localhost:5000/a")]
    [InlineData("wget --post-data a=1 -O {temp}a http://localhost/a")]
    [InlineData("wget -O {temp}a https://example.org/a")]
    [InlineData("rsync -a src/ {temp}copy/")]
    [InlineData("npm test")]
    [InlineData("npm run build")]
    [InlineData("dotnet nuget list source")]
    [InlineData("dotnet test")]
    [InlineData("claude --version")]
    public void Read_only_role_can_look_and_test_locally(string command) => Assert.Equal("default", Decide("Bash", command).Rule);

    [Theory]
    [InlineData("ssh host dir")]
    [InlineData("docker exec box ls")]
    [InlineData("scp a.txt host:/a")]
    [InlineData("Enter-PSSession -ComputerName host")]
    [InlineData("New-PSSession -ComputerName host")]
    [InlineData("Invoke-Command -ComputerName host -ScriptBlock { dir }")]
    [InlineData("Invoke-CimMethod -ClassName Win32_Process -MethodName Create")]
    [InlineData("Register-ScheduledTask -TaskName x")]
    [InlineData("Invoke-RestMethod -Uri https://example.org/a -Method Post")]
    [InlineData("Invoke-WebRequest https://example.org/a -Body a")]
    public void Read_only_role_cannot_act_elsewhere_from_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal((Verdict.Deny, "readonly"), (Decide("PowerShell", command).Verdict, Decide("PowerShell", command).Rule));
    }

    [Theory]
    [InlineData("Invoke-RestMethod https://example.org/a")]
    [InlineData("Invoke-RestMethod -Uri http://localhost:5000/a -Method Post")]
    public void Read_only_role_can_ask_services_from_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.NotEqual("readonly", Decide("PowerShell", command).Rule);
    }

    [Theory]
    [InlineData("mcp__shell__get", """{"command":"ssh host ls"}""")]
    [InlineData("mcp__db__query", """{"command":"psql","args":["-c","select 1"]}""")]
    public void Read_only_role_cannot_act_elsewhere_through_other_tools(string tool, string input) =>
        Assert.Equal("readonly", _world.Decide(tool, input, _world.Scope() with { ReadOnly = true }).Rule);

    [Theory]
    [InlineData("ssh host ls")]
    [InlineData("npm publish")]
    [InlineData("curl -d a=1 https://example.org/a")]
    public void Other_roles_stay_free(string command) => Assert.Equal("default", _world.Decide("Bash", command).Rule);

    private GuardDecision Decide(string tool, string command) => _world.Decide(tool, command, _world.Scope() with { ReadOnly = true });
}
