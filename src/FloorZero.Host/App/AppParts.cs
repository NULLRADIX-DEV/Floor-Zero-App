using System.Reflection;

namespace FloorZero.Host.App;

// A new class is found by itself, no shared list has to know it
internal static class AppParts
{
    public static IReadOnlyList<T> Create<T>(Assembly program, IServiceProvider services) =>
    [
        .. program.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(T)))
            .Select(type => Make<T>(type, services)),
    ];

    private static T Make<T>(Type type, IServiceProvider services)
    {
        try
        {
            return (T)ActivatorUtilities.CreateInstance(services, type);
        }
        catch (Exception exception)
        {
            // Without the message, it can hold a secret
            throw new HostException($"Der Baustein {type.Name} lässt sich nicht anlegen ({exception.GetType().Name}).");
        }
    }
}
