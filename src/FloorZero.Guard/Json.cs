using System.Text.Json;

namespace FloorZero.Guard;

internal static class Json
{
    public static JsonDocument ParseObject(byte[] text, string refusal)
    {
        try
        {
            var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 64 });
            return document.RootElement.ValueKind == JsonValueKind.Object ? document : throw new Refusal(refusal);
        }
        catch (JsonException)
        {
            throw new Refusal(refusal);
        }
    }

    public static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
