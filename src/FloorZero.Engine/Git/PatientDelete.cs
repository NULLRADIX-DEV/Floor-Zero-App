namespace FloorZero.Engine;

internal static class PatientDelete
{
    // Windows holds the files of a killed process open for a moment
    public static async Task RunAsync(Action delete, int attempts, TimeSpan pause, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                delete();
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < attempts)
            {
                await Task.Delay(pause, ct);
            }
        }
    }
}
