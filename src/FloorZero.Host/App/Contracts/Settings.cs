namespace FloorZero.Host.App.Contracts;

public sealed record PersonSettings(string Name, string Mail);

// BlockedWords is null until the CEO confirmed them
public sealed record ProjectSettings(IReadOnlyList<string> Folders, IReadOnlyList<string> Owners, IReadOnlyList<string> Released,
    IReadOnlyList<string> Blocked, IReadOnlyList<string>? BlockedWords);

public sealed record CompanySettings(decimal TopicBudgetUsd);

public sealed record DatabaseSettings(string Server, int Port, string Name, string User, bool HasPassword);

public sealed record DeviceSettings(string Name, string? HouseRules, int WarnAt);

public sealed record LeftOutView(string Name, string Reason);

public sealed record ToolsView(IReadOnlyList<string> Taken, IReadOnlyList<LeftOutView> LeftOut);

// Company is null while the database cannot be read
public sealed record SettingsView(PersonSettings Person, ProjectSettings Projects, CompanySettings? Company,
    DatabaseSettings Database, DeviceSettings Device, ToolsView Tools, bool HasApiKey);

public sealed record SettingsDraft(PersonSettings? Person, ProjectSettings? Projects, CompanySettings? Company, DeviceSettings? Device);

// No password means the stored one stays
public sealed record ConnectionDraft(string Server, int Port, string Name, string User, string? Password, Guid? CompanyId);

public sealed record CompanyChoice(Guid Id, string Name);

public sealed record ConnectAnswer(IReadOnlyList<FieldProblem> Problems, bool Reachable, bool TablesReady, bool Saved, string Message,
    IReadOnlyList<CompanyChoice> Companies);

public sealed record SetMotionRequest(bool On);
