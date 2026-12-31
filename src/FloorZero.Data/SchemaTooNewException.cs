namespace FloorZero.Data;

public sealed class SchemaTooNewException(int databaseVersion, int supportedVersion)
    : Exception($"Database schema {databaseVersion} is newer than supported schema {supportedVersion}.");
