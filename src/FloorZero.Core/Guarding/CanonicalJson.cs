using System.Text.Json;

namespace FloorZero.Core.Guarding;

// Sorted keys, arrays in order, numbers as written
internal static class CanonicalJson
{
    public static void Write(Utf8JsonWriter writer, JsonElement element, Func<string, string>? text = null, string? skip = null)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().Where(p => p.Name != skip).OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    Write(writer, property.Value, text);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray()) Write(writer, item, text);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                var value = element.GetString()!;
                writer.WriteStringValue(text is null ? value : text(value));
                break;
            default:
                writer.WriteRawValue(element.GetRawText());
                break;
        }
    }
}
