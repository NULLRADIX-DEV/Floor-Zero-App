namespace FloorZero.Engine.Accounts;

public sealed record ClaudeAccount(Guid Id, string Name, string ConfigDirectory, int? MaxParallel = null);
