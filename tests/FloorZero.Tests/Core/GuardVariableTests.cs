using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardVariableTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("PATH=x ls")]
    [InlineData("GH_TOKEN=x gh pr list")]
    [InlineData("LD_PRELOAD=x ls")]
    [InlineData("GIT_DIR=x git log")]
    [InlineData("CLAUDE_ENV_FILE=x ls")]
    [InlineData("ANTHROPIC_BASE_URL=x ls")]
    [InlineData("FLOORZERO_GUARD_URL=x ls")]
    [InlineData("DOTNET_GCPath=x dotnet build")]
    [InlineData("CORECLR_ENABLE_PROFILING=1 dotnet run")]
    [InlineData("COMPlus_GCName=x dotnet run")]
    [InlineData("BASH_XTRACEFD=1 ls")]
    [InlineData("PS4=x ls")]
    [InlineData("export SHELLOPTS=xtrace")]
    [InlineData("NODE_OPTIONS=x node a.js")]
    public void Variable_that_decides_what_runs_is_refused(string command) => GuardAssert.Rule(_world, "Bash", command, "unclear");

    [Theory]
    [InlineData("DOTNET_NOLOGO=1 dotnet build")]
    [InlineData("export DOTNET_CLI_TELEMETRY_OPTOUT=1")]
    [InlineData("DEBUG=1 npm test")]
    [InlineData("DOTNET_ENVIRONMENT=Development dotnet run")]
    [InlineData("DOTNET_CLI_UI_LANGUAGE=en dotnet build")]
    [InlineData("HTTPS_PROXY=x npm install")]
    [InlineData("PYTHONPATH=. pytest")]
    [InlineData("FOO=1 ls")]
    public void Harmless_variable_passes(string command) => GuardAssert.Rule(_world, "Bash", command, "default");
}
