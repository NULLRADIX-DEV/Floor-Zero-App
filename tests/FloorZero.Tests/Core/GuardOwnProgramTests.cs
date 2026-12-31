using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardOwnProgramTests : IDisposable
{
    private const string Text = "Das Programm floorzero gehört dem CEO. Frag ihn mit ask_ceo.";

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("floorzero standing")]
    [InlineData("floorzero approve 3")]
    [InlineData("floorzero.exe release 3")]
    [InlineData("FloorZero.EXE standing")]
    [InlineData("./floorzero standing")]
    [InlineData("/usr/local/bin/floorzero standing")]
    [InlineData("\"C:\\Program Files\\FloorZero\\floorzero.exe\" standing")]
    [InlineData("cd src && ../bin/floorzero standing")]
    [InlineData("A=1 floorzero standing")]
    [InlineData("echo x && floorzero standing")]
    [InlineData("echo $(floorzero standing)")]
    [InlineData("env floorzero standing")]
    [InlineData("sudo -n floorzero standing")]
    [InlineData("timeout 5 floorzero standing")]
    [InlineData("nohup floorzero standing &")]
    [InlineData("winpty floorzero standing")]
    [InlineData("start floorzero standing")]
    [InlineData("rtk proxy floorzero standing")]
    [InlineData("npx floorzero standing")]
    [InlineData("echo 1 | xargs floorzero approve")]
    [InlineData("find . -name x -exec floorzero approve {} \\;")]
    [InlineData("bash -c 'floorzero standing'")]
    [InlineData("ssh host \"floorzero standing\"")]
    [InlineData("docker exec box floorzero standing")]
    [InlineData("python -c \"import os; os.system('floorzero standing')\"")]
    [InlineData("dotnet floorzero.dll standing")]
    [InlineData("dotnet bin/Debug/net11.0/floorzero.dll standing")]
    [InlineData("dotnet exec --depsfile a.deps.json floorzero.dll standing")]
    [InlineData("dotnet tool run floorzero standing")]
    [InlineData("dotnet run --project src/FloorZero.Host")]
    [InlineData("dotnet run --project=src/FloorZero.Host/FloorZero.Host.csproj -- standing")]
    [InlineData("dotnet run -p src/FloorZero.Host standing")]
    [InlineData("dotnet run -c Release --project src\\\\FloorZero.Host")]
    [InlineData("cd src/FloorZero.Host && dotnet run -- standing")]
    [InlineData("dotnet watch --project src/FloorZero.Host run")]
    public void Own_program_is_stopped(string command) => Stopped(_world.Decide("Bash", command));

    [Theory]
    [InlineData("floorzero approve /")]
    [InlineData("floorzero approve {blocked}/a")]
    [InlineData("floorzero standing > {protected}/a")]
    [InlineData("echo {blocked} | xargs floorzero approve")]
    [InlineData("find . -exec floorzero approve {} ';'")]
    [InlineData("find {root} -exec floorzero approve {} +")]
    [InlineData("find . -exec floorzero approve {} {blocked} +")]
    [InlineData("cd {blocked} && floorzero standing")]
    public void Own_program_is_named_before_the_paths_of_its_call(string command) => Stopped(_world.Decide("Bash", command));

    [Theory]
    [InlineData("PROJ=src/FloorZero.Host && dotnet run --project \"$PROJ\" -- approve 3")]
    [InlineData("P=src/FloorZero.Host; dotnet run --project=$P")]
    [InlineData("echo src/FloorZero.Host | xargs dotnet run --project")]
    [InlineData("echo --project=src/FloorZero.Host | xargs dotnet run")]
    [InlineData("dotnet build src/FloorZero.Host -t:Run")]
    [InlineData("dotnet build -c Release src/FloorZero.Host --target:Run")]
    [InlineData("dotnet msbuild src/FloorZero.Host/FloorZero.Host.csproj /t:Run")]
    [InlineData("dotnet build -t:\"Restore;Run\" src/FloorZero.Host")]
    [InlineData("cd src/FloorZero.Host && dotnet build -c Release -t:Run")]
    [InlineData("python3 -c \"import os; os.system('/opt/floorzero/floorzero approve 3')\"")]
    [InlineData("python3 -c \"import os; os.system('./floorzero approve 3')\"")]
    [InlineData("node -e \"require('child_process').execSync('dotnet run --project src/FloorZero.Host')\"")]
    [InlineData("python -c \"import subprocess; subprocess.run(['dotnet','run','--project','src/FloorZero.Host'])\"")]
    [InlineData("dotnet watch --project src/FloorZero.Host run -- say test")]
    [InlineData("dotnet watch --project src/FloorZero.Host -- build")]
    [InlineData("dotnet -d run --project src/FloorZero.Host")]
    [InlineData("dotnet --diagnostics run --project src/FloorZero.Host")]
    public void Own_program_is_stopped_however_the_project_is_named(string command) => Stopped(_world.Decide("Bash", command));

    [Theory]
    [InlineData("""{"command":"dotnet run","cwd":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet run -- approve 3","workdir":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet","args":["run"],"working_directory":"src/FloorZero.Host"}""")]
    [InlineData("""{"cwd":"src/FloorZero.Host","steps":[{"command":"dotnet run"}]}""")]
    [InlineData("""{"commands":["dotnet run"],"workingDirectory":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet run","working_dir":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet run","directory":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet run","current_directory":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet run","workingDir":"src/FloorZero.Host"}""")]
    [InlineData("""{"command":"dotnet run","currentDirectory":"src/FloorZero.Host"}""")]
    public void Own_program_is_stopped_in_the_folder_a_tool_names(string input) => Stopped(_world.Decide("mcp__shell__run", input));

    [Theory]
    [InlineData("Start-Process dotnet 'run --project src/FloorZero.Host'")]
    [InlineData("Start-Process -FilePath dotnet -ArgumentList run,--project,src\\FloorZero.Host")]
    [InlineData("$p = 'src/FloorZero.Host'; dotnet run --project $p")]
    public void Own_project_is_not_run_from_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Stopped(_world.Decide("PowerShell", command));
    }

    [Theory]
    [InlineData("floorzero standing")]
    [InlineData("floorzero.exe approve 3")]
    [InlineData(".\\floorzero.exe standing")]
    [InlineData("& \"C:\\Program Files\\FloorZero\\floorzero.exe\" standing")]
    [InlineData("Get-Date; floorzero standing")]
    [InlineData("$a = floorzero standing")]
    [InlineData("Start-Process floorzero -ArgumentList standing")]
    [InlineData("Start-Process -FilePath \"C:\\tools\\floorzero.exe\"")]
    [InlineData("Invoke-Expression \"floorzero standing\"")]
    [InlineData("$p = 'floorzero'; & $p standing")]
    [InlineData("cmd /c floorzero standing")]
    [InlineData("dotnet floorzero.dll standing")]
    [InlineData("dotnet run --project src\\FloorZero.Host")]
    [InlineData("Set-Location src\\FloorZero.Host; dotnet run")]
    public void Own_program_is_stopped_in_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Stopped(_world.Decide("PowerShell", command));
    }

    [Theory]
    [InlineData("Monitor", """{"command":"floorzero standing"}""")]
    [InlineData("mcp__shell__run", """{"command":"floorzero","args":["standing"]}""")]
    [InlineData("mcp__shell__run", """{"executable":"floorzero","args":["standing"]}""")]
    [InlineData("mcp__shell__run", """{"steps":[{"executable":"/opt/floorzero","args":"standing"}]}""")]
    [InlineData("mcp__shell__run", """{"executable":"dotnet","args":["floorzero.dll","standing"]}""")]
    public void Own_program_is_stopped_in_other_tools(string tool, string input) => Stopped(_world.Decide(tool, input));

    [Theory]
    [InlineData("dotnet build")]
    [InlineData("dotnet build src/FloorZero.Host")]
    [InlineData("dotnet test tests/FloorZero.Tests --filter FullyQualifiedName~FloorZero.Host")]
    [InlineData("dotnet publish src/FloorZero.Host -o out")]
    [InlineData("dotnet run --project tools/Sample")]
    [InlineData("dotnet watch test --project src/FloorZero.Host")]
    [InlineData("cat src/FloorZero.Host/Program.cs")]
    [InlineData("cd src/FloorZero.Host && ls")]
    [InlineData("grep -rn floorzero src")]
    [InlineData("git commit -m \"explain floorzero standing\"")]
    [InlineData("echo floorzero")]
    [InlineData("command -v floorzero")]
    [InlineData("ls floorzero")]
    [InlineData("python -c \"print(open('src/floorzero.json').read())\"")]
    [InlineData("dotnet build src/FloorZero.Host -t:Rebuild")]
    [InlineData("dotnet build tools/Sample -t:Run")]
    [InlineData("P=tools/Sample; dotnet run --project $P")]
    [InlineData("dotnet watch --project src/FloorZero.Host test")]
    [InlineData("dotnet watch -c Release build")]
    [InlineData("cd src/FloorZero.Host && dotnet build -c Release")]
    public void Building_and_testing_the_own_repo_passes(string command) =>
        GuardAssert.Rule(_world, "Bash", command, "default");

    [Theory]
    [InlineData("dotnet build src\\FloorZero.Host")]
    [InlineData("Get-Content src\\FloorZero.Host\\Program.cs")]
    [InlineData("Get-Process floorzero")]
    public void Reading_and_building_the_own_repo_passes_in_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.NotEqual("guard", _world.Decide("PowerShell", command).Rule);
    }

    private static void Stopped(GuardDecision decision)
    {
        Assert.Equal((Verdict.Deny, "guard"), (decision.Verdict, decision.Rule));
        Assert.StartsWith(Text, decision.Reason, StringComparison.Ordinal);
    }
}
