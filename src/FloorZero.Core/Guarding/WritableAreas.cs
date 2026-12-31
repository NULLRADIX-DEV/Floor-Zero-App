namespace FloorZero.Core.Guarding;

internal static class WritableAreas
{
    public static bool InWorkAreas(string path, GuardScope scope, LinkCache links) =>
        scope.ExtraWritable.Prepend(scope.WorkFolder).Where(folder => !string.IsNullOrWhiteSpace(folder))
            .Any(folder => GuardPath.IsInside(path, folder, links));

    public static bool Contains(string path, GuardScope scope, LinkCache links) =>
        InWorkAreas(path, scope, links) || InTemp(path, links);

    public static bool InTemp(string path, LinkCache links) =>
        GuardPath.IsInside(path, Path.GetTempPath(), links, includeFolderItself: false);
}
