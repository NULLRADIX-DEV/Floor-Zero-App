namespace FloorZero.Core.Guarding;

public sealed record StandingKind(string Name, string? ContentHash = null)
{
    public const int MaxName = 500;
}
