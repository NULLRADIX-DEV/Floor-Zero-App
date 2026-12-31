using System.Collections;
using System.Reflection;
using FloorZero.Host.App;

namespace FloorZero.Tests.Support;

public static class ContractTypes
{
    private static readonly NullabilityInfoContext Nullability = new();

    public static IReadOnlyList<object> Shapes { get; } =
        typeof(AppContract).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => field.GetValue(null)!).ToList();

    public static IReadOnlyList<Type> Requests { get; } = Arguments(typeof(CallShape<,>), 0);

    public static IReadOnlyList<Type> Answers { get; } = Arguments(typeof(CallShape<,>), 1);

    public static IReadOnlyList<Type> Items { get; } = [.. Arguments(typeof(SectionShape<>), 0), .. Arguments(typeof(FlowShape<>), 0)];

    public static string NameOf(object shape) => (string)shape.GetType().GetProperty("Name")!.GetValue(shape)!;

    public static IReadOnlySet<Type> Reachable(IEnumerable<Type> roots)
    {
        var found = new HashSet<Type>();
        var open = new Stack<Type>(roots);
        while (open.TryPop(out var type))
        {
            var part = PartOf(type);
            if (part.Assembly.GetName().Name is not ("floorzero" or "FloorZero.Core") || !found.Add(part) || part.IsEnum) continue;
            foreach (var property in Properties(part)) open.Push(property.PropertyType);
        }

        return found;
    }

    public static IEnumerable<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => !(property.Name == nameof(ILiveItem.Key) && type.IsAssignableTo(typeof(ILiveItem))));

    public static object Sample(Type type, bool filled)
    {
        if (type == typeof(string)) return "text";
        if (type == typeof(Guid)) return Guid.Parse("0194a1b2-0000-7000-8000-000000000001");
        if (type == typeof(DateTimeOffset)) return new DateTimeOffset(2026, 1, 15, 14, 24, 0, TimeSpan.Zero).AddMicroseconds(1);
        if (type == typeof(bool)) return true;
        if (type == typeof(int)) return 7;
        if (type == typeof(long)) return 7L;
        if (type == typeof(double)) return 0.72;
        if (type == typeof(decimal)) return 1.24m;
        if (type.IsEnum) return Enum.GetValues(type).GetValue(Enum.GetValues(type).Length - 1)!;
        if (Nullable.GetUnderlyingType(type) is { } value) return Sample(value, filled);
        if (ListItem(type) is { } item) return ListOf(item, filled);

        var constructor = type.GetConstructors().Single();
        return constructor.Invoke(constructor.GetParameters().Select(parameter => Argument(parameter, filled)).ToArray());
    }

    private static object? Argument(ParameterInfo parameter, bool filled) =>
        !filled && Nullability.Create(parameter).WriteState == NullabilityState.Nullable ? null : Sample(parameter.ParameterType, filled);

    private static IList ListOf(Type item, bool filled)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(item))!;
        if (filled) list.Add(Sample(item, filled));
        return list;
    }

    private static Type PartOf(Type type) => Nullable.GetUnderlyingType(type) ?? ListItem(type) ?? type;

    private static Type? ListItem(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) ? type.GetGenericArguments()[0] : null;

    private static List<Type> Arguments(Type shape, int position) =>
        Shapes.Select(value => value.GetType()).Where(type => type.GetGenericTypeDefinition() == shape)
            .Select(type => type.GetGenericArguments()[position]).ToList();
}
