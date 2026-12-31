namespace FloorZero.Host.Commands;

public sealed record RunOptions(string Repo, string Text, ModelOptions Session)
{
    public static RunOptions? From(IReadOnlyList<string> arguments) =>
        CommandOptions.Parse(arguments, "--repo", "--text", ModelOptions.ModelName, ModelOptions.BudgetName) is { } values
        && values.TryGetValue("--repo", out var repo)
        && values.TryGetValue("--text", out var text)
        && ModelOptions.From(values) is { } session
            ? new RunOptions(repo, text, session)
            : null;
}
