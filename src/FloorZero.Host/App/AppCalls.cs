using System.Reflection;

namespace FloorZero.Host.App;

public sealed class AppCalls(Assembly program, IServiceProvider services, Action succeeded)
{
    private readonly Dictionary<string, IAppCall> _calls =
        AppParts.Create<IAppCall>(program, services).ToDictionary(call => call.Name);

    public async Task AnswerAsync(HttpContext context, string name)
    {
        if (!_calls.TryGetValue(name, out var call))
        {
            await AppErrors.TellMissingAsync(context);
            return;
        }

        var request = await AppBody.ReadAsync(context, call.RequestType);
        var answer = await call.RunAsync(request, context.RequestAborted);
        succeeded();
        await AppBody.WriteAsync(context, StatusCodes.Status200OK, answer);
    }
}
