namespace FloorZero.Host;

// The message is German and safe to show
public sealed class HostException(string message) : Exception(message);
