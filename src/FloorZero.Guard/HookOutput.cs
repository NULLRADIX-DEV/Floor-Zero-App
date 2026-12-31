using System.Text.Json;

namespace FloorZero.Guard;

internal static class HookOutput
{
    public static void Write(HostAnswer answer)
    {
        var bytes = Build(answer);
        // The console stream of .NET drops a broken pipe without an error
        using var output = new FileStream(Console.OpenStandardOutputHandle(), FileAccess.Write, bufferSize: 0);
        output.Write(bytes);
        output.Flush();
    }

    private static byte[] Build(HostAnswer answer)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("hookSpecificOutput");
            writer.WriteString("hookEventName", answer.Stage.Event);
            if (answer.Stage.IsFirst) WritePermission(writer, answer);
            else WriteBehavior(writer, answer);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static void WritePermission(Utf8JsonWriter writer, HostAnswer answer)
    {
        writer.WriteString("permissionDecision", answer.Decision);
        writer.WriteString("permissionDecisionReason", answer.Reason);
    }

    private static void WriteBehavior(Utf8JsonWriter writer, HostAnswer answer)
    {
        writer.WriteStartObject("decision");
        writer.WriteString("behavior", answer.Decision);
        if (answer.Decision == "deny") writer.WriteString("message", answer.Reason);
        writer.WriteEndObject();
    }
}
