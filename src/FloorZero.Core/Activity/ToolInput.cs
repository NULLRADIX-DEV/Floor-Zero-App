using System.Text;
using System.Text.Json;

namespace FloorZero.Core.Activity;

// Top level strings of a tool input, also of one that was cut off
internal sealed class ToolInput
{
    // Longest tail a cut can leave behind: half a pair of escapes
    private const int BrokenTail = 11;

    private readonly Dictionary<string, string> _values = [];
    private string? _cutName;
    private string? _cutValue;

    public static ToolInput Read(string? json)
    {
        var input = new ToolInput();
        if (string.IsNullOrEmpty(json)) return input;

        try
        {
            input.Fill(Encoding.UTF8.GetBytes(json));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
        }

        return input;
    }

    // Only a complete value: half a path would name the wrong file
    public string? Whole(string name) => _values.GetValueOrDefault(name);

    public string? Text(string name) => Whole(name) ?? (name == _cutName ? _cutValue : null);

    private void Fill(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json, isFinalBlock: false, default);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return;

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString()!;
            var afterName = (int)reader.BytesConsumed;
            if (!reader.Read())
            {
                _cutName = name;
                _cutValue = CutString(json[afterName..].TrimStart(" \t\r\n:"u8));
                return;
            }

            if (reader.TokenType == JsonTokenType.String) _values[name] = reader.GetString()!;
            else if (!reader.TrySkip()) return;
        }
    }

    private static string? CutString(ReadOnlySpan<byte> start)
    {
        if (start is not [(byte)'"', ..]) return null;

        for (var dropped = 0; dropped <= BrokenTail && dropped < start.Length; dropped++)
        {
            try
            {
                var text = JsonSerializer.Deserialize<string>([.. start[..^dropped], (byte)'"']);
                return $"{text?.TrimEnd()}…";
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
            }
        }

        return null;
    }
}
