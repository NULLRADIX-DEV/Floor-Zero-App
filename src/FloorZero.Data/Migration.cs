using System.Globalization;
using System.Reflection;

namespace FloorZero.Data;

internal sealed record Migration(int Version, string FileName, string Sql)
{
    public static IReadOnlyList<Migration> LoadAll()
    {
        var assembly = Assembly.GetExecutingAssembly();
        return [.. assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.Ordinal))
            .Select(name => Load(assembly, name))
            .OrderBy(migration => migration.Version)];
    }

    private static Migration Load(Assembly assembly, string fileName)
    {
        using var reader = new StreamReader(assembly.GetManifestResourceStream(fileName)!);
        var version = int.Parse(fileName.Split('_')[0], CultureInfo.InvariantCulture);
        return new Migration(version, fileName, reader.ReadToEnd());
    }
}
