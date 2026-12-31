using System.Text.Json;

namespace FloorZero.Host.App;

internal static class AppBody
{
    public static async Task<object> ReadAsync(HttpContext context, Type type)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync(context.Request.Body, type, AppJson.Options, context.RequestAborted)
                ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new BadHttpRequestException("The body does not fit");
        }
    }

    // Written as a whole, an answer that fails halfway would look complete
    public static async Task WriteAsync(HttpContext context, int status, object value)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), AppJson.Options);
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.Body.WriteAsync(content, context.RequestAborted);
    }
}
