using System.Text.Json;
using FloorZero.Core;

namespace FloorZero.Host;

public sealed class HostSettingsFile(Func<string, Stream>? create = null)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static string FilePath => Path.Combine(FloorZeroPaths.Home, "settings.json");

    public HostSettings? Read()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        try
        {
            var content = StoreAccess.Read(() => File.ReadAllBytes(FilePath));
            var settings = JsonSerializer.Deserialize<HostSettings>(content, Options);
            return settings is not null && IsComplete(settings) ? settings : throw Broken();
        }
        catch (JsonException)
        {
            throw Broken();
        }
    }

    public void Write(HostSettings settings) =>
        AtomicFile.Write(FilePath, JsonSerializer.SerializeToUtf8Bytes(settings, Options), create);

    // The serializer does not check list entries
    private static bool IsComplete(HostSettings settings) =>
        new[]
        {
            settings.AllowedOwners, settings.ProjectFolders, settings.Released, settings.Blocked,
            settings.BlockedServers, settings.PublishServers, settings.PublishPrograms,
        }
            .All(list => list is null || list.All(entry => entry is not null));

    private static HostException Broken() => new(
        $"{FilePath} ist nicht lesbar. Die Datei bleibt unverändert: bitte reparieren oder umbenennen und floorzero setup neu ausführen.");
}
