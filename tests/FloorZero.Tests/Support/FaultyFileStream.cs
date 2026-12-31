namespace FloorZero.Tests.Support;

internal sealed class FaultyFileStream(string path, Func<Exception?> fault)
    : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 0)
{
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (fault() is { } exception) throw exception;
        base.Write(buffer);
    }
}
