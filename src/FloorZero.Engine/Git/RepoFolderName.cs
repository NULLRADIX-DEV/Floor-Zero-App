using System.Security.Cryptography;
using System.Text;
using FloorZero.Core.Repos;

namespace FloorZero.Engine;

internal static class RepoFolderName
{
    public static string For(RepoLayout layout)
    {
        var identity = RealPath.Resolve(layout.GitCommonDir);
        if (OperatingSystem.IsWindows())
        {
            identity = identity.ToLowerInvariant();
        }

        var leaf = Path.GetFileName(identity);
        var name = leaf == ".git" ? Path.GetFileName(Path.GetDirectoryName(identity)) : leaf;
        return $"{name}-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..8].ToLowerInvariant()}";
    }
}
