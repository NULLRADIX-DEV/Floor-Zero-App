using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardSecondClaudeTests : IDisposable
{
    private const string Text = "Ein zweites Claude startet nur Floor Zero. Gib Arbeit über deinen Auftrag weiter.";

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("claude -p \"do it\"")]
    [InlineData("claude")]
    [InlineData("claude.exe -p x")]
    [InlineData("claude.cmd -p x")]
    [InlineData("./node_modules/.bin/claude -p x")]
    [InlineData("\"C:\\Program Files\\claude\\claude.exe\" -p x")]
    [InlineData("claude --help -p x")]
    [InlineData("claude mcp list")]
    [InlineData("env A=1 claude -p x")]
    [InlineData("timeout 60 claude -p x")]
    [InlineData("winpty claude")]
    [InlineData("start claude")]
    [InlineData("npx claude -p x")]
    [InlineData("npx -y @anthropic-ai/claude-code -p x")]
    [InlineData("npx @anthropic-ai/claude-code@latest -p x")]
    [InlineData("bunx @anthropic-ai/claude-code -p x")]
    [InlineData("pnpm dlx @anthropic-ai/claude-code -p x")]
    [InlineData("yarn dlx @anthropic-ai/claude-code -p x")]
    [InlineData("npm exec @anthropic-ai/claude-code -- -p x")]
    [InlineData("node node_modules/@anthropic-ai/claude-code/cli.js -p x")]
    [InlineData("node /usr/lib/claude-code/cli.js -p x")]
    [InlineData("node node_modules/.bin/claude -p x")]
    [InlineData("echo x | xargs claude -p")]
    [InlineData("echo x | xargs claude --version")]
    [InlineData("echo x | xargs sh -c 'claude -p x'")]
    [InlineData("bash -c 'claude -p x'")]
    [InlineData("sh -c 'cd src && claude -p x'")]
    [InlineData("ssh host \"claude -p x\"")]
    [InlineData("find . -exec claude -p {} \\;")]
    [InlineData("find . -exec sh -c 'claude -p x' \\;")]
    [InlineData("echo $(claude -p x)")]
    [InlineData("python3 -c \"import os; os.system('claude -p x')\"")]
    [InlineData("python -c \"import subprocess; subprocess.run(['claude', '-p', 'x'])\"")]
    [InlineData("node -e \"require('child_process').execSync('npx @anthropic-ai/claude-code -p x')\"")]
    [InlineData("node -e \"require('child_process').spawn('claude', ['-p', 'x'])\"")]
    [InlineData("python -c \"import os; os.system('/usr/bin/claude')\"")]
    [InlineData("node -e \"import('@anthropic-ai/claude-agent-sdk')\"")]
    [InlineData("node -e \"require('@anthropic-ai/claude-agent-sdk')\"")]
    [InlineData("python -c \"import claude_agent_sdk\"")]
    [InlineData("python -c \"from claude_agent_sdk import query\"")]
    [InlineData("python -c \"import subprocess; subprocess.run(args=['claude', '-p', 'x'])\"")]
    public void Second_claude_is_stopped(string command) => Stopped(_world.Decide("Bash", command));

    [Theory]
    [InlineData("claude -p x")]
    [InlineData("claude.cmd -p x")]
    [InlineData("& \"C:\\tools\\claude.exe\" -p x")]
    [InlineData("npx @anthropic-ai/claude-code -p x")]
    [InlineData("Start-Process claude -ArgumentList '-p','x'")]
    [InlineData("Start-Process -FilePath \"C:\\tools\\claude.exe\"")]
    [InlineData("Invoke-Expression \"claude -p x\"")]
    [InlineData("$c = 'claude'; & $c -p x")]
    [InlineData("cmd /c claude -p x")]
    public void Second_claude_is_stopped_in_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Stopped(_world.Decide("PowerShell", command));
    }

    [Theory]
    [InlineData("Monitor", """{"command":"claude -p x"}""")]
    [InlineData("mcp__shell__run", """{"command":"claude","args":["-p","x"]}""")]
    [InlineData("mcp__shell__run", """{"executable":"npx","args":["claude","-p","x"]}""")]
    [InlineData("mcp__shell__run", """{"code":"subprocess.run(['claude','-p','x'])"}""")]
    public void Second_claude_is_stopped_in_other_tools(string tool, string input) => Stopped(_world.Decide(tool, input));

    [Theory]
    [InlineData("tmux new-session 'claude -p x'")]
    [InlineData("tmux send-keys 'claude -p x' Enter")]
    [InlineData("screen -dm claude")]
    public void Terminal_multiplexer_is_not_read(string command) => GuardAssert.Rule(_world, "Bash", command, "unclear");

    [Theory]
    [InlineData("python -c \"print('claude_agent_sdk')\"")]
    [InlineData("pip install claude-agent-sdk")]
    public void Naming_the_sdk_passes(string command) => GuardAssert.Rule(_world, "Bash", command, "default");

    [Theory]
    [InlineData("claude --version")]
    [InlineData("claude --help")]
    [InlineData("claude -v")]
    [InlineData("npx @anthropic-ai/claude-code --version")]
    [InlineData("which claude")]
    [InlineData("command -v claude")]
    [InlineData("echo claude -p x")]
    [InlineData("cat CLAUDE.md")]
    [InlineData("ls .claude")]
    [InlineData("grep -rn \"claude -p\" docs")]
    [InlineData("git commit -m \"explain why claude -p is not used\"")]
    [InlineData("echo \"claude -p\" >> notes.md")]
    [InlineData("cat node_modules/@anthropic-ai/claude-code/cli.js")]
    [InlineData("npm install -g @anthropic-ai/claude-code")]
    [InlineData("python -c \"print(d['claude'])\"")]
    [InlineData("python -c \"print(open('.claude/settings.json').read())\"")]
    [InlineData("python -c \"import os; os.system('claude --version')\"")]
    public void Mentioning_claude_passes(string command) => GuardAssert.Rule(_world, "Bash", command, "default");

    [Theory]
    [InlineData("claude --version")]
    [InlineData("Get-Content CLAUDE.md")]
    [InlineData("git commit -m \"claude notes\"")]
    public void Mentioning_claude_passes_in_powershell(string command)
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
