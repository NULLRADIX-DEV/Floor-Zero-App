namespace FloorZero.Host.Guarding;

internal sealed class PushRefusedException(string reason) : Exception(reason);
