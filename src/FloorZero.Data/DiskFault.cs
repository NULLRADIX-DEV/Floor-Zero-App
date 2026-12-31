namespace FloorZero.Data;

internal static class DiskFault
{
    public static bool Is(Exception exception) => exception is IOException or UnauthorizedAccessException;
}
