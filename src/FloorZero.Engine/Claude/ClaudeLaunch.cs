using System.Collections.ObjectModel;

namespace FloorZero.Engine.Claude;

public sealed record ClaudeLaunch(string Executable, string WorkingDirectory, string Model, string GuardProgram)
{
    public string? ConfigDirectory { get; init; }

    public string? ResumeFrom { get; init; }

    public string? RolePromptFile { get; init; }

    public string? McpConfigFile { get; init; }

    public decimal? MaxBudgetUsd { get; init; }

    public string? ApiKey { get; init; }

    public IReadOnlyDictionary<string, string> Environment { get; init; } = ReadOnlyDictionary<string, string>.Empty;

    // Record printing would show the key and environment values
    public override string ToString() =>
        $"ClaudeLaunch {{ Executable = {Executable}, WorkingDirectory = {WorkingDirectory}, Model = {Model}, GuardProgram = {GuardProgram}, ConfigDirectory = {ConfigDirectory}, "
        + $"ResumeFrom = {ResumeFrom}, RolePromptFile = {RolePromptFile}, McpConfigFile = {McpConfigFile}, "
        + $"MaxBudgetUsd = {MaxBudgetUsd}, HasApiKey = {ApiKey is not null} }}";
}
