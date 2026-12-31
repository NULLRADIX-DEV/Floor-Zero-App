namespace FloorZero.Host.App.Live;

public sealed class TooSlowException() : Exception("The reader did not keep up");
