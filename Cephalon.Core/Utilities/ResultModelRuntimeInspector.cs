using Cephalon.Extensions.Models;
using System.Collections;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;

namespace Cephalon.Core.Utilities;

public static class ResultModelRuntimeInspector
{
    private static readonly Func<object, object?> _missingStatusCodeAccessor = static _ => null;
    private static readonly ConcurrentDictionary<Type, Func<object, object?>> _statusCodeAccessorCache = new();
    private static readonly ConcurrentDictionary<Type, Func<object, int, object>> _wrapFactoryCache = new();
    private static readonly ConcurrentDictionary<Type, bool> _wrappedTypeCache = new();

    public static bool IsAlreadyWrapped(object? value)
    {
        if (value is null)
            return false;

        if (value is JsonElement)
            return false;

        if (value is IDictionary dictionary)
            return ContainsWrappedKeys(dictionary);

        var valueType = value.GetType();
        if (valueType.IsPrimitive || valueType == typeof(string) || valueType.Namespace?.StartsWith("System", StringComparison.Ordinal) == true)
            return false;

        return _wrappedTypeCache.GetOrAdd(valueType, static type =>
        {
            if (InheritsFromOpenGeneric(type, typeof(ResultModel<>)))
                return true;

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (IsWrappedPropertyName(property.Name))
                    return true;
            }

            return false;
        });
    }

    public static bool TryExtractStatusCode(object? value, out int statusCode)
    {
        statusCode = 0;
        if (value is null)
            return false;

        if (value is IDictionary dictionary)
        {
            foreach (var key in dictionary.Keys)
            {
                if (key is string keyName &&
                    (string.Equals(keyName, "status_code", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(keyName, "StatusCode", StringComparison.OrdinalIgnoreCase)))
                {
                    return HttpStatusPicker.TryPickHttpStatusFromRaw(dictionary[key], out statusCode);
                }
            }

            return false;
        }

        var accessor = _statusCodeAccessorCache.GetOrAdd(value.GetType(), BuildStatusCodeAccessor);
        if (ReferenceEquals(accessor, _missingStatusCodeAccessor))
            return false;

        return HttpStatusPicker.TryPickHttpStatusFromRaw(accessor(value), out statusCode);
    }

    public static object WrapResult(object value, int statusCode)
    {
        ArgumentNullException.ThrowIfNull(value);

        var factory = _wrapFactoryCache.GetOrAdd(value.GetType(), BuildWrapFactory);
        return factory(value, statusCode);
    }

    private static bool ContainsWrappedKeys(IDictionary dictionary)
    {
        foreach (var key in dictionary.Keys)
        {
            if (key is string keyName && IsWrappedPropertyName(keyName))
                return true;
        }

        return false;
    }

    private static bool IsWrappedPropertyName(string propertyName)
        => string.Equals(propertyName, "status_code", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(propertyName, "StatusCode", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(propertyName, "statusCode", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(propertyName, "data", StringComparison.OrdinalIgnoreCase);

    private static bool InheritsFromOpenGeneric(Type type, Type openGenericType)
    {
        for (var currentType = type; currentType is not null && currentType != typeof(object); currentType = currentType.BaseType)
        {
            if (currentType.IsGenericType && currentType.GetGenericTypeDefinition() == openGenericType)
                return true;
        }

        return false;
    }

    private static Func<object, object?> BuildStatusCodeAccessor(Type type)
    {
        var property = type.GetProperty("status_code", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                       ?? type.GetProperty("StatusCode", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                       ?? type.GetProperty("statusCode", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

        if (property?.CanRead != true)
            return _missingStatusCodeAccessor;

        var instanceParameter = Expression.Parameter(typeof(object), "instance");
        var castInstance = Expression.Convert(instanceParameter, type);
        var propertyAccess = Expression.Property(castInstance, property);
        var boxedValue = Expression.Convert(propertyAccess, typeof(object));

        return Expression.Lambda<Func<object, object?>>(boxedValue, instanceParameter).Compile();
    }

    private static Func<object, int, object> BuildWrapFactory(Type valueType)
    {
        var wrappedType = typeof(ResultModel<>).MakeGenericType(valueType);
        var constructor = wrappedType.GetConstructor([valueType, typeof(int), typeof(string), typeof(string)]);
        if (constructor is null)
            return static (value, statusCode) => ResultModel.Obj(value, statusCode);

        var valueParameter = Expression.Parameter(typeof(object), "value");
        var statusCodeParameter = Expression.Parameter(typeof(int), "statusCode");
        var constructorCall = Expression.New(
            constructor,
            Expression.Convert(valueParameter, valueType),
            statusCodeParameter,
            Expression.Constant(null, typeof(string)),
            Expression.Constant(null, typeof(string)));

        var boxedResult = Expression.Convert(constructorCall, typeof(object));
        return Expression.Lambda<Func<object, int, object>>(boxedResult, valueParameter, statusCodeParameter).Compile();
    }
}
