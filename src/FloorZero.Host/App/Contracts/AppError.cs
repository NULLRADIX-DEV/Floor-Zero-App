namespace FloorZero.Host.App.Contracts;

public enum AppErrorCode { Refused, Database, Missing, Failed }

public sealed record AppError(AppErrorCode Code, string Message);
