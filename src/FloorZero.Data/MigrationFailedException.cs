namespace FloorZero.Data;

public sealed class MigrationFailedException(string fileName, Exception innerException)
    : Exception($"Migration {fileName} failed: {innerException.Message}", innerException);
