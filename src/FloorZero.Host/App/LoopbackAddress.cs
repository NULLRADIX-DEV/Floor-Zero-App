using System.Net;
using System.Security.Cryptography;

namespace FloorZero.Host.App;

public static class LoopbackAddress
{
    // A fresh origin for every run
    public static IPAddress New() => new(
    [
        127,
        (byte)RandomNumberGenerator.GetInt32(1, 256),
        (byte)RandomNumberGenerator.GetInt32(256),
        (byte)RandomNumberGenerator.GetInt32(1, 255),
    ]);
}
