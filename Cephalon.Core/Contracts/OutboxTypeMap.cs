using Cephalon.Core.Interfaces;
using System.Reflection;

namespace Cephalon.Core.Contracts;

public sealed class OutboxTypeMap : IOutboxTypeMap
{
    private readonly Dictionary<string, Type> _map = new(StringComparer.Ordinal);

    public OutboxTypeMap Register<T>(string? typeName = null)
        => Register(typeof(T), typeName);

    public OutboxTypeMap Register(Type type, string? typeName = null)
    {
        ArgumentNullException.ThrowIfNull(type);

        var key = string.IsNullOrWhiteSpace(typeName) ? type.FullName! : typeName;
        _map[key] = type;

        return this;
    }

    public OutboxTypeMap RegisterAssembly(Assembly assembly, Func<Type, bool>? predicate = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        foreach (var type in GetLoadableTypes(assembly))
        {
            if (type is null || type.IsAbstract || type.IsInterface)
                continue;

            if (predicate is not null && !predicate(type))
                continue;

            Register(type);
        }

        return this;
    }

    public bool TryResolve(string typeName, out Type type)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            type = null!;
            return false;
        }

        if (_map.TryGetValue(typeName, out type))
            return true;

        type = Type.GetType(typeName, throwOnError: false)!;
        return type is not null;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(type => type is not null)!;
        }
    }
}
