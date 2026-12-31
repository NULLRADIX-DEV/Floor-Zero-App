using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeStartInfoOptionTests
{
    private static readonly ClaudeLaunch Launch = new(FakeClaude.Path, AppContext.BaseDirectory, "haiku", GuardProgram.Path);

    [Fact]
    public void Resume_value_with_a_leading_dash_is_refused()
    {
        var exception = Assert.Throws<ArgumentException>(() => ClaudeStartInfo.Create(Launch with { ResumeFrom = "--print" }));

        Assert.Contains("--resume", exception.Message);
    }

    [Fact]
    public void Model_with_a_leading_dash_is_refused()
    {
        var exception = Assert.Throws<ArgumentException>(() => ClaudeStartInfo.Create(Launch with { Model = "-haiku" }));

        Assert.Contains("--model", exception.Message);
    }

    [Fact]
    public void System_prompt_file_with_a_leading_dash_is_refused()
    {
        var exception = Assert.Throws<ArgumentException>(() => ClaudeStartInfo.Create(Launch with { RolePromptFile = "-role.md" }));

        Assert.Contains("--append-system-prompt-file", exception.Message);
    }

    [Fact]
    public void Negative_budget_is_refused()
    {
        var exception = Assert.Throws<ArgumentException>(() => ClaudeStartInfo.Create(Launch with { MaxBudgetUsd = -1 }));

        Assert.Contains("--max-budget-usd", exception.Message);
    }

    [Fact]
    public void Values_without_a_leading_dash_pass()
    {
        var info = ClaudeStartInfo.Create(Launch with { ResumeFrom = "a-b.jsonl" });

        Assert.Contains("a-b.jsonl", info.ArgumentList);
    }
}
