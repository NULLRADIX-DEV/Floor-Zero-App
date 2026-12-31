using System.Text.Json;

namespace FloorZero.Host.App.Radio;

// The stations of the page are the only foreign sound it may load
public static class RadioHosts
{
    public static IReadOnlyList<string> Origins { get; } = Read();

    private static string[] Read()
    {
        using var list = typeof(RadioHosts).Assembly.GetManifestResourceStream("stations.json")!;
        using var stations = JsonDocument.Parse(list);
        return [.. stations.RootElement.EnumerateArray()
            .Select(station => new Uri(station.GetProperty("address").GetString()!).GetLeftPart(UriPartial.Authority))
            .Distinct()];
    }
}
