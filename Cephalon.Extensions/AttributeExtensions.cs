using System.Collections;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Cephalon.Extensions;

public static class AttributeExtensions
{
    private static readonly ConcurrentDictionary<SubmitTypeCacheKey, SubmitTypeMetadata> s_submitTypeMetadataCache = new();
    private static readonly JsonSerializerOptions s_defaultJsonSerializerOptions = new(JsonSerializerDefaults.Web);

    public static JsonNode? ExcludedToSubmit(object? data)
    {
        return ExcludedToSubmit(data, null);
    }

    public static JsonNode? ExcludedToSubmit(object? data, JsonSerializerOptions? jsonSerializerOptions)
    {
        if (data is null)
        {
            return null;
        }

        var serializerOptions = jsonSerializerOptions ?? s_defaultJsonSerializerOptions;
        return CreateFilteredNode(data, serializerOptions, new HashSet<object>(ReferenceEqualityComparer.Instance));
    }

    public static StringContent ExcludedToSubmit(
        object? data,
        JsonSerializerOptions? jsonSerializerOptions,
        MediaTypeHeaderValue? mediaType)
    {
        var serializerOptions = jsonSerializerOptions ?? s_defaultJsonSerializerOptions;
        var filteredNode = ExcludedToSubmit(data, serializerOptions);
        var json = filteredNode?.ToJsonString(serializerOptions) ?? "null";

        return new StringContent(
            json,
            ResolveEncoding(mediaType),
            mediaType?.MediaType ?? "application/json");
    }

    private static JsonNode? CreateFilteredNode(
        object? value,
        JsonSerializerOptions serializerOptions,
        HashSet<object> visitedReferences)
    {
        if (value is null)
        {
            return null;
        }

        if (value is JsonNode jsonNode)
        {
            return jsonNode.DeepClone();
        }

        var runtimeType = value.GetType();
        if (IsSimpleValue(runtimeType))
        {
            return JsonSerializer.SerializeToNode(value, runtimeType, serializerOptions);
        }

        var trackReference = !runtimeType.IsValueType;
        if (trackReference && !visitedReferences.Add(value))
        {
            return JsonSerializer.SerializeToNode(value, runtimeType, serializerOptions);
        }

        try
        {
            var node = JsonSerializer.SerializeToNode(value, runtimeType, serializerOptions);
            return FilterNode(node, value, serializerOptions, visitedReferences);
        }
        finally
        {
            if (trackReference)
            {
                visitedReferences.Remove(value);
            }
        }
    }

    private static JsonNode? FilterNode(
        JsonNode? node,
        object value,
        JsonSerializerOptions serializerOptions,
        HashSet<object> visitedReferences)
    {
        return node switch
        {
            JsonObject jsonObject => FilterObjectNode(jsonObject, value, serializerOptions, visitedReferences),
            JsonArray jsonArray => FilterArrayNode(jsonArray, value, serializerOptions, visitedReferences),
            _ => node
        };
    }

    private static JsonObject FilterObjectNode(
        JsonObject jsonObject,
        object value,
        JsonSerializerOptions serializerOptions,
        HashSet<object> visitedReferences)
    {
        if (value is IDictionary dictionary)
        {
            FilterDictionaryValues(jsonObject, dictionary, serializerOptions, visitedReferences);
            return jsonObject;
        }

        var metadata = GetSubmitTypeMetadata(value.GetType(), serializerOptions);

        foreach (var excludedJsonName in metadata.ExcludedJsonNames)
        {
            jsonObject.Remove(excludedJsonName);
        }

        foreach (var member in metadata.SerializableMembers)
        {
            if (!jsonObject.TryGetPropertyValue(member.JsonName, out _))
            {
                continue;
            }

            var childValue = member.GetValue(value);
            jsonObject[member.JsonName] = childValue is null
                ? null
                : CreateFilteredNode(childValue, serializerOptions, visitedReferences);
        }

        return jsonObject;
    }

    private static JsonArray FilterArrayNode(
        JsonArray jsonArray,
        object value,
        JsonSerializerOptions serializerOptions,
        HashSet<object> visitedReferences)
    {
        if (value is string || value is not IEnumerable enumerable)
        {
            return jsonArray;
        }

        var index = 0;
        foreach (var item in enumerable)
        {
            if (index >= jsonArray.Count)
            {
                break;
            }

            jsonArray[index] = item is null
                ? null
                : CreateFilteredNode(item, serializerOptions, visitedReferences);
            index++;
        }

        return jsonArray;
    }

    private static void FilterDictionaryValues(
        JsonObject jsonObject,
        IDictionary dictionary,
        JsonSerializerOptions serializerOptions,
        HashSet<object> visitedReferences)
    {
        foreach (var property in jsonObject.ToList())
        {
            object? dictionaryValue = null;

            if (dictionary.Contains(property.Key))
            {
                dictionaryValue = dictionary[property.Key];
            }
            else
            {
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (string.Equals(entry.Key?.ToString(), property.Key, StringComparison.Ordinal))
                    {
                        dictionaryValue = entry.Value;
                        break;
                    }
                }
            }

            jsonObject[property.Key] = dictionaryValue is null
                ? null
                : CreateFilteredNode(dictionaryValue, serializerOptions, visitedReferences);
        }
    }

    private static SubmitTypeMetadata GetSubmitTypeMetadata(Type type, JsonSerializerOptions serializerOptions)
    {
        var cacheKey = new SubmitTypeCacheKey(
            Type: type,
            IncludeFields: serializerOptions.IncludeFields,
            NamingPolicyIdentity: serializerOptions.PropertyNamingPolicy?.GetType().AssemblyQualifiedName ?? string.Empty);

        return s_submitTypeMetadataCache.GetOrAdd(
            cacheKey,
            static (key, state) => CreateSubmitTypeMetadata(key.Type, state),
            serializerOptions);
    }

    private static SubmitTypeMetadata CreateSubmitTypeMetadata(Type type, JsonSerializerOptions serializerOptions)
    {
        var excludedJsonNames = new HashSet<string>(StringComparer.Ordinal);
        var serializableMembers = new Dictionary<string, SubmitMemberMetadata>(StringComparer.Ordinal);

        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            var jsonName = ResolveJsonName(property, serializerOptions);
            if (HasExcludeSubmitAttribute(property))
            {
                excludedJsonNames.Add(jsonName);
                continue;
            }

            serializableMembers.TryAdd(
                jsonName,
                new SubmitMemberMetadata(jsonName, property.GetValue));
        }

        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!ShouldInspectField(field, serializerOptions))
            {
                continue;
            }

            var jsonName = ResolveJsonName(field, serializerOptions);
            if (excludedJsonNames.Contains(jsonName))
            {
                continue;
            }

            if (HasExcludeSubmitAttribute(field))
            {
                excludedJsonNames.Add(jsonName);
                continue;
            }

            serializableMembers.TryAdd(
                jsonName,
                new SubmitMemberMetadata(jsonName, field.GetValue));
        }

        return new SubmitTypeMetadata(excludedJsonNames, serializableMembers.Values.ToArray());
    }

    private static bool HasExcludeSubmitAttribute(PropertyInfo property)
    {
        if (property.IsDefined(typeof(ExcludeSubmitAttribute), inherit: true))
        {
            return true;
        }

        if (TryGetBackingField(property, out var backingField) &&
            backingField.IsDefined(typeof(ExcludeSubmitAttribute), inherit: true))
        {
            return true;
        }

        return TryGetMatchingConstructorParameter(property.DeclaringType, property.Name, out var parameter) &&
               parameter.IsDefined(typeof(ExcludeSubmitAttribute), inherit: true);
    }

    private static bool HasExcludeSubmitAttribute(FieldInfo field)
    {
        if (field.IsDefined(typeof(ExcludeSubmitAttribute), inherit: true))
        {
            return true;
        }

        var normalizedFieldName = NormalizeFieldName(field.Name);
        return TryGetMatchingConstructorParameter(field.DeclaringType, normalizedFieldName, out var parameter) &&
               parameter.IsDefined(typeof(ExcludeSubmitAttribute), inherit: true);
    }

    private static bool TryGetBackingField(PropertyInfo property, out FieldInfo backingField)
    {
        var backingFieldName = $"<{property.Name}>k__BackingField";
        backingField = property.DeclaringType?.GetField(backingFieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        return backingField is not null;
    }

    private static bool TryGetMatchingConstructorParameter(Type? declaringType, string memberName, out ParameterInfo parameter)
    {
        parameter = default!;
        if (declaringType is null)
        {
            return false;
        }

        foreach (var constructor in declaringType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            parameter = constructor
                .GetParameters()
                .FirstOrDefault(p => string.Equals(p.Name, memberName, StringComparison.OrdinalIgnoreCase));

            if (parameter is not null)
            {
                return true;
            }
        }

        return false;
    }

    private static string ResolveJsonName(MemberInfo member, JsonSerializerOptions serializerOptions)
    {
        var jsonPropertyName = member.GetCustomAttribute<JsonPropertyNameAttribute>(inherit: true)?.Name;
        if (!string.IsNullOrWhiteSpace(jsonPropertyName))
        {
            return jsonPropertyName;
        }

        if (member is PropertyInfo property &&
            TryGetBackingField(property, out var backingField))
        {
            jsonPropertyName = backingField.GetCustomAttribute<JsonPropertyNameAttribute>(inherit: true)?.Name;
            if (!string.IsNullOrWhiteSpace(jsonPropertyName))
            {
                return jsonPropertyName;
            }
        }

        return serializerOptions.PropertyNamingPolicy?.ConvertName(member.Name) ?? member.Name;
    }

    private static bool ShouldInspectField(FieldInfo field, JsonSerializerOptions serializerOptions)
    {
        if (field.IsStatic)
        {
            return false;
        }

        if (field.Name.Contains("k__BackingField", StringComparison.Ordinal))
        {
            return field.IsDefined(typeof(ExcludeSubmitAttribute), inherit: true) ||
                   field.IsDefined(typeof(JsonPropertyNameAttribute), inherit: true);
        }

        return serializerOptions.IncludeFields ||
               field.IsPublic ||
               field.IsDefined(typeof(JsonIncludeAttribute), inherit: true) ||
               field.IsDefined(typeof(JsonPropertyNameAttribute), inherit: true);
    }

    private static string NormalizeFieldName(string fieldName)
    {
        if (fieldName.StartsWith("<", StringComparison.Ordinal) &&
            fieldName.Contains('>'))
        {
            var endIndex = fieldName.IndexOf('>');
            return fieldName[1..endIndex];
        }

        return fieldName;
    }

    private static bool IsSimpleValue(Type type)
    {
        if (type.IsPrimitive || type.IsEnum)
        {
            return true;
        }

        return type == typeof(string) ||
               type == typeof(decimal) ||
               type == typeof(Guid) ||
               type == typeof(DateTime) ||
               type == typeof(DateTimeOffset) ||
               type == typeof(DateOnly) ||
               type == typeof(TimeOnly) ||
               type == typeof(TimeSpan) ||
               type == typeof(Uri);
    }

    private static Encoding ResolveEncoding(MediaTypeHeaderValue? mediaType)
    {
        if (!string.IsNullOrWhiteSpace(mediaType?.CharSet))
        {
            try
            {
                return Encoding.GetEncoding(mediaType.CharSet);
            }
            catch (ArgumentException)
            {
            }
        }

        return Encoding.UTF8;
    }

    private sealed record SubmitTypeMetadata(
        IReadOnlySet<string> ExcludedJsonNames,
        IReadOnlyList<SubmitMemberMetadata> SerializableMembers);

    private sealed record SubmitTypeCacheKey(
        Type Type,
        bool IncludeFields,
        string NamingPolicyIdentity);

    private sealed record SubmitMemberMetadata(
        string JsonName,
        Func<object, object?> GetValue);
}
