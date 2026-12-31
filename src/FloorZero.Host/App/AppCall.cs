namespace FloorZero.Host.App;

public sealed record CallShape<TRequest, TAnswer>(string Name);

public interface IAppCall
{
    string Name { get; }

    Type RequestType { get; }

    Task<object> RunAsync(object request, CancellationToken ct);
}

public abstract class AppCall<TRequest, TAnswer>(CallShape<TRequest, TAnswer> shape) : IAppCall
    where TRequest : notnull
    where TAnswer : notnull
{
    public string Name => shape.Name;

    public Type RequestType => typeof(TRequest);

    public abstract Task<TAnswer> RunAsync(TRequest request, CancellationToken ct);

    async Task<object> IAppCall.RunAsync(object request, CancellationToken ct) => await RunAsync((TRequest)request, ct);
}
