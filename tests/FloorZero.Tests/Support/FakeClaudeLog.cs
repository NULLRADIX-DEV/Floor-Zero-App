using System.Text;
using System.Text.Json;

namespace FloorZero.Tests.Support;

public static class FakeClaudeLog
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static IReadOnlyList<JsonElement> Read(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd();
        var complete = text[..(text.LastIndexOf('\n') + 1)];
        return complete.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonDocument.Parse(line).RootElement).ToList();
    }

    public static async Task<IReadOnlyList<JsonElement>> WaitForAsync(
        string path, Func<IReadOnlyList<JsonElement>, bool> condition, CancellationToken cancellation, TimeSpan? limit = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(limit ?? Timeout);
        try
        {
            while (true)
            {
                var entries = Read(path);
                if (condition(entries))
                {
                    return entries;
                }

                await Task.Delay(10, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("The fake log did not reach the expected state");
        }
    }

    public static bool HasKind(this JsonElement entry, string kind) => entry.GetProperty("kind").GetString() == kind;
}
