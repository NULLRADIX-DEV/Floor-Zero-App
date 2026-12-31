using System.Text.Json;
using FloorZero.Core.Text;

namespace FloorZero.Engine.GitHub;

// One call of gh and what its answer means
internal sealed class GhCalls(GhRunner gh)
{
    public Task<ProcessOutput> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct) => gh(arguments, ct);

    // The exit code is null when gh gave no answer
    public async Task<(int? ExitCode, string Error)> TryAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        try
        {
            var result = await gh(arguments, ct);
            return (result.ExitCode, result.Error.Trim());
        }
        catch (GhException exception)
        {
            return (null, exception.Message);
        }
    }

    // null when gh cannot say
    public async Task<T?> TryReadApiAsync<T>(string path, Func<string, T> read, CancellationToken ct)
    {
        try
        {
            return await ReadApiAsync(path, read, ct);
        }
        catch (GhException)
        {
            return default;
        }
    }

    public async Task<T> ReadApiAsync<T>(string path, Func<string, T> read, CancellationToken ct) =>
        Parse(Output(await gh(["api", path], ct)), read);

    public static string Output(ProcessOutput result) => result.ExitCode == 0
        ? result.Output
        : throw new GhException($"gh ist mit Code {result.ExitCode} gescheitert: {SecretRedactor.Redact(result.Error.Trim())}");

    public static T Parse<T>(string json, Func<string, T> read)
    {
        try
        {
            return read(json);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new GhException("Die Antwort von gh ließ sich nicht lesen. Bitte prüfe die Version der GitHub CLI.");
        }
    }
}
