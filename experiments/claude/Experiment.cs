namespace FloorZero.ClaudeExperiments;

internal sealed record Experiment(string Name, Func<Workspace, Task> RunAsync);
