using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

public enum AccountStage { Unmeasured, Ready, Full, SignInNeeded, Unusable }

// Used is 0 to 1
public sealed record LimitWindowView(string Name, double? Used, DateTimeOffset? ResetsAt);

public sealed record AccountView(Guid Id, string Name, AccountStage Stage, string? Reason, IReadOnlyList<LimitWindowView> Windows, int Running,
    int? MaxParallel, DateTimeOffset? FreeAt, bool Warns, string? Forecast, string SignInCommand) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record SaveAccountRequest(Guid? Id, string Name, string? Folder, int? MaxParallel);

public sealed record SetApiKeyRequest(string Value);
