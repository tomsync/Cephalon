using Cephalon.Core.Interfaces;
using System;
using System.Collections.Generic;

namespace Cephalon.Core.Contracts;

public sealed class OutboxTypeMap : IOutboxTypeMap
{
    private readonly Dictionary<string, Type> _map = new(StringComparer.Ordinal);

    public OutboxTypeMap Register<T>(string? typeName = null)
        => Register(typeof(T), typeName);

    public OutboxTypeMap Register(Type type, string? typeName = null)
    {
        if (type is null)
            throw new ArgumentNullException(nameof(type));

        var key = string.IsNullOrWhiteSpace(typeName) ? type.FullName! : typeName;
        _map[key] = type;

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
}