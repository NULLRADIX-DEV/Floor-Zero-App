using System.Data.Common;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App;

// Only a HostException is safe to show
internal static class AppErrors
{
    private static readonly AppError Database = new(AppErrorCode.Database, "Die Datenbank antwortet nicht.");
    private static readonly AppError Missing = new(AppErrorCode.Missing, "Das kann Floor Zero noch nicht.");
    private static readonly AppError Failed = new(AppErrorCode.Failed, "Das hat nicht geklappt. Versuch es noch einmal.");

    public static async Task CatchAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var (status, error) = exception switch
            {
                HostException => (StatusCodes.Status400BadRequest, new AppError(AppErrorCode.Refused, exception.Message)),
                DbException => (StatusCodes.Status503ServiceUnavailable, Database),
                BadHttpRequestException request => (request.StatusCode, Failed),
                _ => (StatusCodes.Status500InternalServerError, Failed),
            };
            await AppBody.WriteAsync(context, status, error);
        }
    }

    public static Task TellMissingAsync(HttpContext context) =>
        AppBody.WriteAsync(context, StatusCodes.Status501NotImplemented, Missing);
}
