using System.Net;
using System.Reflection;

namespace FloorZero.Host.App;

// Port 0 takes a free one
public sealed record AppOptions(int Port = 0, string? WebFolder = null)
{
    // Where the calls are looked for
    internal Assembly Calls { get; init; } = typeof(AppOptions).Assembly;

    // Those of this program without it
    internal IReadOnlyList<ILiveSource>? Sources { get; init; }

    // A random one without it
    internal IPAddress? Address { get; init; }
}
