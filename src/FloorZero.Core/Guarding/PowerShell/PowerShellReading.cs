using System.Text.Json;

namespace FloorZero.Core.Guarding;

public sealed record PowerShellReading(
    IReadOnlyList<ShellToken> Tokens, IReadOnlyList<string> Kinds, IReadOnlyList<string> EachTime, IReadOnlyList<string> Unclear,
    IReadOnlyList<string> NoKind) // read for the rules, but never stands
{
    // An answer of the reader program that misses a part is no reading
    public static JsonSerializerOptions Json { get; } = new() { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    public static PowerShellReading Unreadable(string hint) => new([], [], [], [hint], []);
}
