using System.Text;

namespace FloorZero.Engine.Claude;

internal static class LineReader
{
    private const int BufferSize = 64 * 1024;

    // Cancelling hands over the unfinished last line instead of dropping it
    public static async Task ReadAsync(TextReader reader, Action<string> onLine, Action onData, CancellationToken ct)
    {
        var buffer = new char[BufferSize];
        var pending = new StringBuilder();
        try
        {
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                onData();
                Split(buffer.AsSpan(0, count), pending, onLine);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
        }

        if (pending.Length > 0)
        {
            onLine(pending.ToString());
        }
    }

    private static void Split(ReadOnlySpan<char> chunk, StringBuilder pending, Action<string> onLine)
    {
        int end;
        while ((end = chunk.IndexOf('\n')) >= 0)
        {
            pending.Append(chunk[..end]);
            if (pending.Length > 0 && pending[^1] == '\r')
            {
                pending.Length--;
            }

            onLine(pending.ToString());
            pending.Clear();
            chunk = chunk[(end + 1)..];
        }

        pending.Append(chunk);
    }
}
