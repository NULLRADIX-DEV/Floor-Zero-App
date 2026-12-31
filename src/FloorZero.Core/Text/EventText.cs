namespace FloorZero.Core.Text;

public static class EventText
{
    public const int MaxBytes = 65536;

    // Redact first: a cut could leave half a secret that no pattern finds
    public static string Clean(string text) => Utf8Limit.Cut(SecretRedactor.Redact(text), MaxBytes);
}
