namespace FloorZero.Core.Guarding;

public sealed class InvalidToolInputException(string message) : Exception(message);
