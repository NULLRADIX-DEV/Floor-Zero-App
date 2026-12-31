namespace FloorZero.Core.Guarding;

public sealed record TouchedPath(string Path, PathAccess Access, bool Dynamic = false)
{
    public bool IsWrite => Access is PathAccess.Write or PathAccess.Displace or PathAccess.DeleteTree;

    public bool Covers => Access is PathAccess.Search or PathAccess.Displace or PathAccess.DeleteTree or PathAccess.Unknown;

    public bool Reaches(string folder, LinkCache? links = null) =>
        !Dynamic && (GuardPath.IsInside(Path, folder, links) || Covers && GuardPath.IsInside(folder, Path, links));
}
