using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FloorZero.Core.Text;

namespace FloorZero.Core.Guarding;

// What the CEO reads before he grants a call
public static class CallSummary
{
    private const int MaxLength = 980;

    private static readonly JsonWriterOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // Null when the real call cannot be shown
    public static string? Of(ToolRequest request, string reason)
    {
        var redacts = false;
        string Watch(string text)
        {
            redacts |= SecretRedactor.Redact(text) != text;
            return text;
        }

        // The CEO reads the PowerShell question without knowing the tools
        var plain = request.Tool == "PowerShell";
        var folder = Watch(request.WorkingDirectory);
        var lines = new List<string> { reason };
        if (!plain) lines.Add($"Ordner: {folder}");
        if (ShellTools.Contains(request.Tool) && request.Input.TryGetProperty(ShellTools.Command, out var value) && value.ValueKind == JsonValueKind.String)
        {
            var command = Watch(value.GetString()!);
            lines.Add(CutInMiddle($"{(plain ? "Befehl" : request.Tool)}: {command}"));
            var others = request.Input.EnumerateObject().Where(p => p.Name is not (ShellTools.Command or ShellTools.Description)).ToList();
            if (others.Count > 0) lines.Add(CutInMiddle(Watch(Json(writer => WriteObject(writer, others, Watch)))));
        }
        else
        {
            // Escapes would hide a secret from the patterns, so each text is checked on its own too
            var input = Json(writer => CanonicalJson.Write(writer, request.Input, Watch));
            lines.Add(CutInMiddle(Watch($"{request.Tool}: {input}")));
        }

        if (plain) lines.Add($"Im Ordner: {folder}");
        if (redacts) return null;
        if (ToolInspector.Inspect(request).Git.Any(git => git.Push is not null)) lines.Add("Die Zustimmung gilt für den Stand beim Push.");
        return string.Join('\n', lines);
    }

    private static void WriteObject(Utf8JsonWriter writer, List<JsonProperty> properties, Func<string, string> text)
    {
        writer.WriteStartObject();
        foreach (var property in properties.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            writer.WritePropertyName(property.Name);
            CanonicalJson.Write(writer, property.Value, text);
        }

        writer.WriteEndObject();
    }

    private static string Json(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, Readable))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    // The dangerous part often stands at the end
    internal static string CutInMiddle(string text, int max = MaxLength)
    {
        if (text.Length <= max) return text;
        var half = max / 2;
        var head = char.IsHighSurrogate(text[half - 1]) ? half - 1 : half;
        var tail = text.Length - half;
        if (char.IsLowSurrogate(text[tail])) tail++;
        return $"{text[..head]} [... {tail - head} Zeichen fehlen ...] {text[tail..]}";
    }
}
