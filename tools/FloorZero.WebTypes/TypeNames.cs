using System.Reflection;
using System.Text.Json.Serialization;
using FloorZero.Host.App.Contracts;

namespace FloorZero.WebTypes;

// Also collects the records and enums that still need a declaration
internal sealed class TypeNames
{
    private static readonly Dictionary<Type, string> Plain = new()
    {
        [typeof(string)] = "string",
        [typeof(Guid)] = "string",
        [typeof(DateTimeOffset)] = "string",
        [typeof(int)] = "number",
        [typeof(long)] = "number",
        [typeof(double)] = "number",
        [typeof(decimal)] = "number",
        [typeof(bool)] = "boolean",
    };

    private readonly Dictionary<string, Type> _named = new(StringComparer.Ordinal);
    private readonly Queue<Type> _open = new();
    private readonly NullabilityInfoContext _nullability = new();

    // Only the plain ignore is understood, every other attribute changes the JSON
    public static void RefuseJsonAttributes(MemberInfo member, string place)
    {
        var unknown = member.GetCustomAttributes<JsonAttribute>()
            .FirstOrDefault(attribute => attribute is not JsonIgnoreAttribute { Condition: JsonIgnoreCondition.Always });
        if (unknown is not null) throw new NotSupportedException($"{place}: {unknown.GetType().Name} is not supported");
    }

    public string Of(Type record, PropertyInfo property) =>
        Of(property.PropertyType, _nullability.Create(property), $"{record.Name}.{property.Name}");

    public string Named(Type type, string place)
    {
        var isRecord = !type.IsGenericType && type.GetMethod("<Clone>$") is not null;
        if (!type.IsEnum && !isRecord) throw new NotSupportedException($"{place}: {type.Name} has no TypeScript type");
        if (type.IsDefined(typeof(FlagsAttribute))) throw new NotSupportedException($"{place}: {type.Name} is a flags enum");
        if (type.Name is TypeScriptWriter.Calls or TypeScriptWriter.Sections or TypeScriptWriter.Flows)
            throw new NotSupportedException($"{place}: the name {type.Name} is taken");
        RefuseJsonAttributes(type, $"{place}: {type.Name}");

        if (_named.TryAdd(type.Name, type)) _open.Enqueue(type);
        else if (_named[type.Name] != type) throw new NotSupportedException($"{place}: two types are called {type.Name}");

        return type.Name;
    }

    public bool TryTake(out Type type) => _open.TryDequeue(out type!);

    private string Of(Type type, NullabilityInfo nullability, string place)
    {
        var bare = Nullable.GetUnderlyingType(type) ?? type;
        var name = bare == typeof(object) && place == $"{nameof(LiveChange)}.{nameof(LiveChange.Items)}"
            ? "unknown"
            : Plain.GetValueOrDefault(bare) ?? (IsList(bare)
                ? ListOf(Of(bare.GetGenericArguments()[0], nullability.GenericTypeArguments[0], place))
                : Named(bare, place));

        return nullability.ReadState == NullabilityState.Nullable ? $"{name} | null" : name;
    }

    private static bool IsList(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);

    private static string ListOf(string item) => item.Contains(' ') ? $"readonly ({item})[]" : $"readonly {item}[]";
}
