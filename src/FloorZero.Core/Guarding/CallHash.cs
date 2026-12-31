using System.Security.Cryptography;
using System.Text.Json;

namespace FloorZero.Core.Guarding;

public static class CallHash
{
    public static string Of(Guid sessionId, string tool, string workingDirectory, JsonElement input, IReadOnlyList<string> contents)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            // An array keeps the parts apart
            writer.WriteStartArray();
            writer.WriteStringValue(sessionId);
            writer.WriteStringValue(tool);
            writer.WriteStringValue(workingDirectory);
            CanonicalJson.Write(writer, input, skip: ShellTools.Contains(tool) ? ShellTools.Description : null);
            writer.WriteStartArray();
            foreach (var content in contents) writer.WriteStringValue(content);
            writer.WriteEndArray();
            writer.WriteEndArray();
        }

        return Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
    }
}
