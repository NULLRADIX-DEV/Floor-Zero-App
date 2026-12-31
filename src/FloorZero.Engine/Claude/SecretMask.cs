using System.Text.Encodings.Web;
using System.Text.Json;
using FloorZero.Core.Text;

namespace FloorZero.Engine.Claude;

internal sealed class SecretMask
{
    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string[] _variants;

    public SecretMask(IEnumerable<string> secrets) =>
        _variants = [.. secrets.Where(secret => secret.Length > 0).SelectMany(Variants).Distinct().OrderByDescending(variant => variant.Length)];

    public string Apply(string text) => _variants.Aggregate(text, (current, variant) => current.Replace(variant, SecretRedactor.Removed, StringComparison.Ordinal));

    // Claude writes JSON, so a secret may appear escaped
    private static IEnumerable<string> Variants(string secret)
    {
        yield return secret;
        yield return JsonEncodedText.Encode(secret).ToString();
        yield return JsonSerializer.Serialize(secret, Relaxed)[1..^1];
    }
}
