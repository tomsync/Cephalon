using Cephalon.Extensions;
using Snowfake.ix.Abstractions;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Cephalon.Core.Extensions;

/// <summary>
/// Applies sieve-style filter, search, and sort expressions to queryable sources.
/// Supported examples:
/// <code>
/// email@=*example.com
/// profile.city==Bangkok
/// tags[]==vip
/// orders[].status==paid
/// orders[].items[].sku==SKU-001
/// (profile.city==Bangkok,tags[]==vip)||orders[].status==paid
/// </code>
/// See <c>docs/sieve-querying.md</c> for the full syntax matrix and examples.
/// </summary>
internal static partial class SieveDynamicLinqHelper
{
    private const string SieveRegex = @"^(?<property>[\w\.\[\]]+?)(?<operator>!_=\*|!@=\*|!=\*|==\*|_-=\*|_=\*|@=\*|!_-=|!_=|!@=|@=|_=|_-=|==|!=|>=|<=|>|<)(?<value>.*)$";

    private static readonly Regex _sieveRegex = CreateSieveRegex();
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, SievePropertyDescriptor>> _filterablePropertiesCache = new();
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, SievePropertyDescriptor>> _sortablePropertiesCache = new();
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, SievePropertyDescriptor>> _searchablePropertiesCache = new();

    private static readonly MethodInfo _enumerableAnyMethodDefinition = typeof(Enumerable)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(method => method.Name == nameof(Enumerable.Any) && method.GetParameters().Length == 2);

    private static readonly MethodInfo _queryableOrderByMethodDefinition = GetQueryableOrderingMethod(nameof(Queryable.OrderBy));
    private static readonly MethodInfo _queryableOrderByDescendingMethodDefinition = GetQueryableOrderingMethod(nameof(Queryable.OrderByDescending));
    private static readonly MethodInfo _queryableThenByMethodDefinition = GetQueryableOrderingMethod(nameof(Queryable.ThenBy));
    private static readonly MethodInfo _queryableThenByDescendingMethodDefinition = GetQueryableOrderingMethod(nameof(Queryable.ThenByDescending));

    private static readonly MethodInfo _stringContainsMethod = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
    private static readonly MethodInfo _stringStartsWithMethod = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;
    private static readonly MethodInfo _stringEndsWithMethod = typeof(string).GetMethod(nameof(string.EndsWith), [typeof(string)])!;
    private static readonly MethodInfo _stringToLowerMethod = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;

    public static IQueryable<T> ApplyFilters<T>(IQueryable<T> query, string? filters)
    {
        if (string.IsNullOrWhiteSpace(filters))
            return query;

        var descriptors = GetFilterableProperties<T>();
        if (descriptors.Count == 0)
            return query;

        var predicate = BuildFilterPredicate<T>(filters, descriptors);
        return predicate is null
            ? query
            : query.Where(predicate);
    }

    public static IQueryable<T> ApplySorting<T>(IQueryable<T> query, string? sorts)
    {
        if (string.IsNullOrWhiteSpace(sorts))
            return query;

        var descriptors = GetSortableProperties<T>();
        if (descriptors.Count == 0)
            return query;

        IOrderedQueryable<T>? orderedQuery = null;

        foreach (var raw in SplitTopLevel(sorts, ",")
                     .Select(segment => segment.Trim())
                     .Where(segment => !string.IsNullOrWhiteSpace(segment)))
        {
            var isDescending = raw.StartsWith("-", StringComparison.Ordinal);
            var requestedName = isDescending ? raw[1..] : raw;

            if (!descriptors.TryGetValue(requestedName, out var descriptor))
                continue;

            var keySelector = BuildSortKeySelector<T>(descriptor);
            if (keySelector is null)
                continue;

            orderedQuery = ApplyOrdering(orderedQuery ?? query, keySelector, isDescending, orderedQuery is not null);
        }

        return orderedQuery ?? query;
    }

    public static IQueryable<T> ApplySearch<T>(IQueryable<T> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var descriptors = GetSearchableProperties<T>()
            .Values
            .ToArray();

        if (descriptors.Length == 0)
            return query;

        var predicate = BuildSearchPredicate<T>(search, descriptors);
        return predicate is null
            ? query
            : query.Where(predicate);
    }

    private static Expression<Func<T, bool>>? BuildFilterPredicate<T>(
        string filters,
        IReadOnlyDictionary<string, SievePropertyDescriptor> descriptors)
    {
        var parameter = Expression.Parameter(typeof(T), "item");
        var body = BuildFilterBody(parameter, filters, descriptors);
        return body is null
            ? null
            : Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private static Expression? BuildFilterBody(
        ParameterExpression parameter,
        string expression,
        IReadOnlyDictionary<string, SievePropertyDescriptor> descriptors)
    {
        var normalized = StripWrappingParentheses(expression.Trim());
        if (string.IsNullOrWhiteSpace(normalized))
            return null;

        var orParts = SplitTopLevel(normalized, "||");
        if (orParts.Count > 1)
        {
            return CombineExpressions(
                orParts.Select(part => BuildFilterBody(parameter, part, descriptors)),
                Expression.OrElse);
        }

        var andParts = SplitTopLevel(normalized, ",");
        if (andParts.Count > 1)
        {
            return CombineExpressions(
                andParts.Select(part => BuildFilterBody(parameter, part, descriptors)),
                Expression.AndAlso);
        }

        return BuildFilterConditionExpression(parameter, normalized, descriptors);
    }

    private static Expression? BuildFilterConditionExpression(
        ParameterExpression parameter,
        string filter,
        IReadOnlyDictionary<string, SievePropertyDescriptor> descriptors)
    {
        var match = _sieveRegex.Match(filter.Trim());
        if (!match.Success)
            return null;

        var requestedProperty = match.Groups["property"].Value;
        var operation = match.Groups["operator"].Value;
        var rawValue = match.Groups["value"].Value;

        if (!descriptors.TryGetValue(requestedProperty, out var descriptor))
            return null;

        var valueParts = ExpandValueParts(rawValue);
        if (valueParts.Count == 0)
            return BuildSingleFilterConditionExpression(parameter, descriptor, operation, string.Empty);

        if (valueParts.Count == 1)
            return BuildSingleFilterConditionExpression(parameter, descriptor, operation, valueParts[0]);

        return CombineExpressions(
            valueParts.Select(part => BuildSingleFilterConditionExpression(parameter, descriptor, operation, part)),
            valueParts.Separator == ValueSeparator.And
                ? Expression.AndAlso
                : Expression.OrElse);
    }

    private static Expression? BuildSingleFilterConditionExpression(
        ParameterExpression parameter,
        SievePropertyDescriptor descriptor,
        string operation,
        string rawValue)
        => BuildPropertyPredicate(
            parameter,
            descriptor.PathSegments,
            property => BuildTerminalConditionExpression(property, descriptor.PropertyType, operation, rawValue));

    private static Expression<Func<T, bool>>? BuildSearchPredicate<T>(
        string search,
        IReadOnlyList<SievePropertyDescriptor> descriptors)
    {
        var parameter = Expression.Parameter(typeof(T), "item");
        Expression? finalExpression = null;

        foreach (var term in search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            Expression? termExpression = null;

            foreach (var descriptor in descriptors)
            {
                var condition = BuildPropertyPredicate(
                    parameter,
                    descriptor.PathSegments,
                    property => BuildSearchTerminalCondition(property, descriptor.PropertyType, term));

                if (condition is null)
                    continue;

                termExpression = termExpression is null
                    ? condition
                    : Expression.OrElse(termExpression, condition);
            }

            if (termExpression is null)
                continue;

            finalExpression = finalExpression is null
                ? termExpression
                : Expression.AndAlso(finalExpression, termExpression);
        }

        return finalExpression is null
            ? null
            : Expression.Lambda<Func<T, bool>>(finalExpression, parameter);
    }

    private static Expression? BuildPropertyPredicate(
        Expression current,
        IReadOnlyList<PathSegment> segments,
        Func<Expression, Expression?> terminalFactory)
    {
        if (segments.Count == 0)
            return terminalFactory(current);

        var segment = segments[0];
        var next = Expression.PropertyOrField(current, segment.Name);

        if (segment.IsCollection)
        {
            if (!TryGetCollectionElementType(next.Type, out var elementType))
                return null;

            var itemParameter = Expression.Parameter(elementType, "item");
            var inner = BuildPropertyPredicate(itemParameter, segments.Skip(1).ToArray(), terminalFactory);
            if (inner is null)
                return null;

            var anyMethod = _enumerableAnyMethodDefinition.MakeGenericMethod(elementType);
            var anyCall = Expression.Call(anyMethod, next, Expression.Lambda(inner, itemParameter));

            if (!CanBeNull(next.Type))
                return anyCall;

            return Expression.AndAlso(
                Expression.NotEqual(next, Expression.Constant(null, next.Type)),
                anyCall);
        }

        var nested = BuildPropertyPredicate(next, segments.Skip(1).ToArray(), terminalFactory);
        if (nested is null)
            return null;

        if (current is ParameterExpression || !CanBeNull(current.Type))
            return nested;

        return Expression.AndAlso(
            Expression.NotEqual(current, Expression.Constant(null, current.Type)),
            nested);
    }

    private static Expression? BuildTerminalConditionExpression(
        Expression property,
        Type propertyType,
        string operation,
        string rawValue)
    {
        var effectiveType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;

        if (IsStringOperation(operation))
        {
            if (effectiveType != typeof(string))
                return null;

            if (!TryConvertFilterValue(rawValue, propertyType, out var converted) || converted is null)
                return null;

            return BuildStringOperationExpression(property, operation, converted.ToString()!);
        }

        if (!TryConvertFilterValue(rawValue, propertyType, out var value))
            return null;

        return BuildComparisonExpression(property, operation, value);
    }

    private static Expression? BuildSearchTerminalCondition(Expression property, Type propertyType, string rawTerm)
    {
        var effectiveType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;

        if (effectiveType == typeof(string))
        {
            return BuildContainsLikeExpression(property, rawTerm);
        }

        var containsLike = BuildContainsLikeExpression(property, rawTerm);
        var exactMatch = BuildSearchExactMatchExpression(property, propertyType, rawTerm);

        return CombineExpressions([containsLike, exactMatch], Expression.OrElse);
    }

    private static Expression? BuildStringOperationExpression(Expression property, string operation, string value)
    {
        var ignoreCase = operation.Contains('*', StringComparison.Ordinal);
        var negate = operation.StartsWith("!", StringComparison.Ordinal);
        var normalizedValue = ignoreCase ? value.ToLowerInvariant() : value;
        var constant = Expression.Constant(normalizedValue);
        var propertyForCompare = ignoreCase ? Expression.Call(property, _stringToLowerMethod) : property;

        Expression positive = operation switch
        {
            "@=" or "!@=" or "@=*" or "!@=*" => Expression.Call(propertyForCompare, _stringContainsMethod, constant),
            "_=" or "!_=" or "_=*" or "!_=*" => Expression.Call(propertyForCompare, _stringStartsWithMethod, constant),
            "_-=" or "!_-=" or "_-=*" or "!_-=*" => Expression.Call(propertyForCompare, _stringEndsWithMethod, constant),
            "==*" or "!=*" => Expression.Equal(propertyForCompare, constant),
            _ => Expression.Equal(property, Expression.Constant(value))
        };

        positive = Expression.AndAlso(
            Expression.NotEqual(property, Expression.Constant(null, property.Type)),
            positive);

        return negate
            ? Expression.Not(positive)
            : positive;
    }

    private static Expression? BuildComparisonExpression(Expression property, string operation, object? value)
    {
        if (value is null)
        {
            if (!CanBeNull(property.Type))
            {
                return operation switch
                {
                    "==" => Expression.Constant(false),
                    "!=" => Expression.Constant(true),
                    _ => null
                };
            }

            var nullConstant = Expression.Constant(null, property.Type);
            return operation switch
            {
                "==" => Expression.Equal(property, nullConstant),
                "!=" => Expression.NotEqual(property, nullConstant),
                _ => null
            };
        }

        var effectiveType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;
        if (!effectiveType.IsInstanceOfType(value))
            return null;

        Expression right = Expression.Constant(value, effectiveType);
        if (property.Type != effectiveType)
            right = Expression.Convert(right, property.Type);

        return operation switch
        {
            "==" or "==*" => Expression.Equal(property, right),
            "!=" or "!=*" => Expression.NotEqual(property, right),
            ">" when SupportsRelationalComparison(effectiveType) => Expression.GreaterThan(property, right),
            "<" when SupportsRelationalComparison(effectiveType) => Expression.LessThan(property, right),
            ">=" when SupportsRelationalComparison(effectiveType) => Expression.GreaterThanOrEqual(property, right),
            "<=" when SupportsRelationalComparison(effectiveType) => Expression.LessThanOrEqual(property, right),
            _ => null
        };
    }

    private static LambdaExpression? BuildSortKeySelector<T>(SievePropertyDescriptor descriptor)
    {
        if (descriptor.ContainsCollection)
            return null;

        var parameter = Expression.Parameter(typeof(T), "item");
        var body = BuildNullSafeSortAccess(parameter, descriptor.PathSegments);
        return body is null
            ? null
            : Expression.Lambda(body, parameter);
    }

    private static Expression? BuildNullSafeSortAccess(Expression current, IReadOnlyList<PathSegment> segments)
    {
        if (segments.Count == 0)
            return current;

        var segment = segments[0];
        if (segment.IsCollection)
            return null;

        var next = Expression.PropertyOrField(current, segment.Name);
        if (segments.Count == 1)
            return next;

        var nested = BuildNullSafeSortAccess(next, segments.Skip(1).ToArray());
        if (nested is null)
            return null;

        if (!CanBeNull(next.Type))
            return nested;

        return WrapNullSafeSortAccess(next, nested);
    }

    private static Expression WrapNullSafeSortAccess(Expression nullableOwner, Expression valueWhenNotNull)
    {
        var resultType = valueWhenNotNull.Type;

        if (CanBeNull(resultType))
        {
            return Expression.Condition(
                Expression.Equal(nullableOwner, Expression.Constant(null, nullableOwner.Type)),
                Expression.Constant(null, resultType),
                valueWhenNotNull);
        }

        var liftedType = typeof(Nullable<>).MakeGenericType(resultType);
        return Expression.Condition(
            Expression.Equal(nullableOwner, Expression.Constant(null, nullableOwner.Type)),
            Expression.Constant(null, liftedType),
            Expression.Convert(valueWhenNotNull, liftedType));
    }

    private static IOrderedQueryable<T> ApplyOrdering<T>(
        IQueryable<T> query,
        LambdaExpression keySelector,
        bool descending,
        bool thenBy)
    {
        var methodDefinition = thenBy
            ? (descending ? _queryableThenByDescendingMethodDefinition : _queryableThenByMethodDefinition)
            : (descending ? _queryableOrderByDescendingMethodDefinition : _queryableOrderByMethodDefinition);

        return (IOrderedQueryable<T>)methodDefinition
            .MakeGenericMethod(typeof(T), keySelector.ReturnType)
            .Invoke(null, [query, keySelector])!;
    }

    private static MethodInfo GetQueryableOrderingMethod(string methodName)
        => typeof(Queryable)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == methodName && method.GetParameters().Length == 2);

    private static IReadOnlyDictionary<string, SievePropertyDescriptor> GetFilterableProperties<T>()
        => _filterablePropertiesCache.GetOrAdd(
            typeof(T),
            type => BuildPropertyMap(
                type,
                attribute => attribute.CanFilter,
                includeCollectionDescriptors: true,
                leafTypePredicate: IsSupportedLeafType));

    private static IReadOnlyDictionary<string, SievePropertyDescriptor> GetSortableProperties<T>()
        => _sortablePropertiesCache.GetOrAdd(
            typeof(T),
            type => BuildPropertyMap(
                type,
                attribute => attribute.CanSort,
                includeCollectionDescriptors: false,
                leafTypePredicate: IsSupportedLeafType));

    private static IReadOnlyDictionary<string, SievePropertyDescriptor> GetSearchableProperties<T>()
        => _searchablePropertiesCache.GetOrAdd(
            typeof(T),
            type => BuildPropertyMap(
                type,
                attribute => attribute.CanSearch,
                includeCollectionDescriptors: true,
                leafTypePredicate: IsSearchableType));

    private static IReadOnlyDictionary<string, SievePropertyDescriptor> BuildPropertyMap(
        Type type,
        Func<SieveAttribute, bool> predicate,
        bool includeCollectionDescriptors,
        Func<Type, bool> leafTypePredicate)
    {
        var descriptors = new Dictionary<string, SievePropertyDescriptor>(StringComparer.OrdinalIgnoreCase);
        TraverseProperties(type, string.Empty, string.Empty, predicate, includeCollectionDescriptors, leafTypePredicate, descriptors);
        return descriptors;
    }

    private static void TraverseProperties(
        Type type,
        string propertyPathPrefix,
        string requestedNamePrefix,
        Func<SieveAttribute, bool> predicate,
        bool includeCollectionDescriptors,
        Func<Type, bool> leafTypePredicate,
        IDictionary<string, SievePropertyDescriptor> descriptors)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead)
                continue;

            var attribute = property.GetCustomAttribute<SieveAttribute>();
            var requestedSegmentName = attribute?.Name ?? property.Name;
            var propertyName = property.Name;

            if (TryGetCollectionElementType(property.PropertyType, out var elementType))
            {
                var propertyPath = string.IsNullOrWhiteSpace(propertyPathPrefix)
                    ? $"{propertyName}[]"
                    : $"{propertyPathPrefix}.{propertyName}[]";

                var requestedName = string.IsNullOrWhiteSpace(requestedNamePrefix)
                    ? $"{requestedSegmentName}[]"
                    : $"{requestedNamePrefix}.{requestedSegmentName}[]";

                if (includeCollectionDescriptors &&
                    attribute is not null &&
                    predicate(attribute) &&
                    leafTypePredicate(elementType))
                {
                    descriptors[requestedName] = CreateDescriptor(requestedName, propertyPath, elementType);
                }

                if (CanTraverse(elementType))
                {
                    TraverseProperties(
                        elementType,
                        propertyPath,
                        requestedName,
                        predicate,
                        includeCollectionDescriptors,
                        leafTypePredicate,
                        descriptors);
                }

                continue;
            }

            var propertyPathWithoutCollection = string.IsNullOrWhiteSpace(propertyPathPrefix)
                ? propertyName
                : $"{propertyPathPrefix}.{propertyName}";

            var requestedNameWithoutCollection = string.IsNullOrWhiteSpace(requestedNamePrefix)
                ? requestedSegmentName
                : $"{requestedNamePrefix}.{requestedSegmentName}";

            if (attribute is not null &&
                predicate(attribute) &&
                leafTypePredicate(property.PropertyType))
            {
                descriptors[requestedNameWithoutCollection] = CreateDescriptor(
                    requestedNameWithoutCollection,
                    propertyPathWithoutCollection,
                    property.PropertyType);
            }

            if (CanTraverse(property.PropertyType))
            {
                TraverseProperties(
                    Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType,
                    propertyPathWithoutCollection,
                    requestedNameWithoutCollection,
                    predicate,
                    includeCollectionDescriptors,
                    leafTypePredicate,
                    descriptors);
            }
        }
    }

    private static SievePropertyDescriptor CreateDescriptor(string requestedName, string propertyPath, Type propertyType)
    {
        var pathSegments = ParsePathSegments(propertyPath);
        return new SievePropertyDescriptor(
            requestedName,
            propertyPath,
            propertyType,
            pathSegments,
            pathSegments.Any(static segment => segment.IsCollection),
            IsSearchableType(propertyType));
    }

    private static IReadOnlyList<PathSegment> ParsePathSegments(string propertyPath)
        => propertyPath
            .Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(segment =>
            {
                var isCollection = segment.EndsWith("[]", StringComparison.Ordinal);
                var name = isCollection ? segment[..^2] : segment;
                return new PathSegment(name, isCollection);
            })
            .ToArray();

    private static bool CanTraverse(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;

        if (effectiveType == typeof(string))
            return false;

        if (TryGetCollectionElementType(effectiveType, out var elementType))
            return CanTraverse(elementType) || IsSupportedLeafType(elementType);

        return effectiveType.IsClass && effectiveType != typeof(Uri) && effectiveType != typeof(Version);
    }

    private static bool TryGetCollectionElementType(Type type, out Type elementType)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        if (effectiveType == typeof(string))
        {
            elementType = null!;
            return false;
        }

        if (effectiveType.IsArray)
        {
            elementType = effectiveType.GetElementType()!;
            return true;
        }

        var enumerableType = effectiveType == typeof(System.Collections.IEnumerable)
            ? null
            : effectiveType
                .GetInterfaces()
                .Append(effectiveType)
                .FirstOrDefault(candidate =>
                    candidate.IsGenericType &&
                    candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>));

        if (enumerableType is not null)
        {
            elementType = enumerableType.GetGenericArguments()[0];
            return true;
        }

        elementType = null!;
        return false;
    }

    private static bool CanBeNull(Type type)
        => !type.IsValueType || Nullable.GetUnderlyingType(type) is not null;

    private static bool IsSupportedLeafType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;

        if (effectiveType == typeof(string) ||
            effectiveType == typeof(bool) ||
            effectiveType == typeof(byte) ||
            effectiveType == typeof(sbyte) ||
            effectiveType == typeof(short) ||
            effectiveType == typeof(ushort) ||
            effectiveType == typeof(int) ||
            effectiveType == typeof(uint) ||
            effectiveType == typeof(long) ||
            effectiveType == typeof(ulong) ||
            effectiveType == typeof(float) ||
            effectiveType == typeof(double) ||
            effectiveType == typeof(decimal) ||
            effectiveType == typeof(char) ||
            effectiveType == typeof(Guid) ||
            effectiveType == typeof(DateTime) ||
            effectiveType == typeof(DateTimeOffset) ||
            effectiveType == typeof(DateOnly) ||
            effectiveType == typeof(TimeOnly) ||
            effectiveType == typeof(TimeSpan))
        {
            return true;
        }

        return effectiveType.IsEnum;
    }

    private static bool IsSearchableType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        return effectiveType == typeof(string) ||
               IsSupportedLeafType(type) ||
               ImplementsSfid(effectiveType);
    }

    private static bool TryConvertFilterValue(string rawValue, Type targetType, out object? value)
    {
        var effectiveType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        var normalized = UnescapeValue(rawValue.Trim());

        if (string.Equals(normalized, "null", StringComparison.OrdinalIgnoreCase))
        {
            value = null;
            return true;
        }

        if (effectiveType == typeof(string))
        {
            value = normalized;
            return true;
        }

        if (TryConvertSfidValue(normalized, effectiveType, out value))
            return true;

        if (effectiveType == typeof(byte) && byte.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var byteValue))
        {
            value = byteValue;
            return true;
        }

        if (effectiveType == typeof(sbyte) && sbyte.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sbyteValue))
        {
            value = sbyteValue;
            return true;
        }

        if (effectiveType == typeof(short) && short.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var shortValue))
        {
            value = shortValue;
            return true;
        }

        if (effectiveType == typeof(ushort) && ushort.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ushortValue))
        {
            value = ushortValue;
            return true;
        }

        if (effectiveType == typeof(int) && int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
        {
            value = intValue;
            return true;
        }

        if (effectiveType == typeof(uint) && uint.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var uintValue))
        {
            value = uintValue;
            return true;
        }

        if (effectiveType == typeof(long) && long.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var longValue))
        {
            value = longValue;
            return true;
        }

        if (effectiveType == typeof(ulong) && ulong.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ulongValue))
        {
            value = ulongValue;
            return true;
        }

        if (effectiveType == typeof(float) && float.TryParse(normalized, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var floatValue))
        {
            value = floatValue;
            return true;
        }

        if (effectiveType == typeof(double) && double.TryParse(normalized, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var doubleValue))
        {
            value = doubleValue;
            return true;
        }

        if (effectiveType == typeof(decimal) && decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var decimalValue))
        {
            value = decimalValue;
            return true;
        }

        if (effectiveType == typeof(bool) && bool.TryParse(normalized, out var boolValue))
        {
            value = boolValue;
            return true;
        }

        if (effectiveType == typeof(char) && char.TryParse(normalized, out var charValue))
        {
            value = charValue;
            return true;
        }

        if (effectiveType == typeof(Guid) && Guid.TryParse(normalized, out var guidValue))
        {
            value = guidValue;
            return true;
        }

        if (effectiveType == typeof(DateTimeOffset) &&
            DateTimeOffset.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTimeOffsetValue))
        {
            value = dateTimeOffsetValue;
            return true;
        }

        if (effectiveType == typeof(DateTime) &&
            DateTime.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTimeValue))
        {
            value = dateTimeValue;
            return true;
        }

        if (effectiveType == typeof(DateOnly) &&
            DateOnly.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnlyValue))
        {
            value = dateOnlyValue;
            return true;
        }

        if (effectiveType == typeof(TimeOnly) &&
            TimeOnly.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timeOnlyValue))
        {
            value = timeOnlyValue;
            return true;
        }

        if (effectiveType == typeof(TimeSpan) &&
            TimeSpan.TryParse(normalized, CultureInfo.InvariantCulture, out var timeSpanValue))
        {
            value = timeSpanValue;
            return true;
        }

        if (effectiveType.IsEnum)
        {
            if (Enum.TryParse(effectiveType, normalized, true, out var enumValue))
            {
                value = enumValue;
                return true;
            }

            if (int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var enumNumber))
            {
                value = Enum.ToObject(effectiveType, enumNumber);
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool TryConvertSearchValue(string rawValue, Type targetType, out object? value)
    {
        var effectiveType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (effectiveType == typeof(string))
        {
            var text = UnescapeValue(rawValue.Trim());
            value = text;
            return !string.IsNullOrWhiteSpace(text);
        }

        return TryConvertFilterValue(rawValue, targetType, out value) && value is not null;
    }

    private static bool SupportsRelationalComparison(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        return effectiveType == typeof(byte) ||
               effectiveType == typeof(sbyte) ||
               effectiveType == typeof(short) ||
               effectiveType == typeof(ushort) ||
               effectiveType == typeof(int) ||
               effectiveType == typeof(uint) ||
               effectiveType == typeof(long) ||
               effectiveType == typeof(ulong) ||
               effectiveType == typeof(float) ||
               effectiveType == typeof(double) ||
               effectiveType == typeof(decimal) ||
               effectiveType == typeof(char) ||
               effectiveType == typeof(DateTime) ||
               effectiveType == typeof(DateTimeOffset) ||
               effectiveType == typeof(DateOnly) ||
               effectiveType == typeof(TimeOnly) ||
               effectiveType == typeof(TimeSpan);
    }

    private static Expression? BuildContainsLikeExpression(Expression property, string rawTerm)
    {
        var effectiveType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;
        var loweredTerm = Expression.Constant(rawTerm.ToLowerInvariant());

        if (effectiveType == typeof(string))
        {
            var loweredProperty = Expression.Call(property, _stringToLowerMethod);
            var contains = Expression.Call(loweredProperty, _stringContainsMethod, loweredTerm);

            return Expression.AndAlso(
                Expression.NotEqual(property, Expression.Constant(null, property.Type)),
                contains);
        }

        if (!IsSearchableType(property.Type))
            return null;

        if (ImplementsSfid(effectiveType))
            return null;

        var toStringMethod = property.Type.GetMethod(nameof(ToString), Type.EmptyTypes);
        if (toStringMethod is null || toStringMethod.ReturnType != typeof(string))
            return null;

        var textValue = Expression.Call(property, toStringMethod);
        var loweredTextValue = Expression.Call(textValue, _stringToLowerMethod);
        var containsText = Expression.Call(loweredTextValue, _stringContainsMethod, loweredTerm);

        if (!CanBeNull(property.Type))
            return containsText;

        return Expression.AndAlso(
            Expression.NotEqual(property, Expression.Constant(null, property.Type)),
            containsText);
    }

    private static Expression? BuildSearchExactMatchExpression(Expression property, Type propertyType, string rawTerm)
    {
        var effectiveType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;
        if (effectiveType == typeof(string))
            return null;

        if (!TryConvertSearchValue(rawTerm, propertyType, out var converted) || converted is null)
            return null;

        return BuildComparisonExpression(property, "==", converted);
    }

    private static bool ImplementsSfid(Type type)
        => type.GetInterfaces().Any(interfaceType =>
            interfaceType.IsGenericType &&
            interfaceType.GetGenericTypeDefinition() == typeof(ISfid<>));

    private static bool TryConvertSfidValue(string rawValue, Type targetType, out object? value)
    {
        value = null;

        if (!ImplementsSfid(targetType))
            return false;

        if (!long.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var longValue))
            return false;

        var fromInt64Method = targetType.GetMethod(
            "FromInt64",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(long)],
            modifiers: null);

        if (fromInt64Method is null)
            return false;

        value = fromInt64Method.Invoke(null, [longValue]);
        return value is not null;
    }

    private static bool IsStringOperation(string operation)
        => operation is "@=" or "!@=" or "_=" or "!_=" or "_-=" or "!_-=" or "@=*" or "!@=*" or "_=*" or "!_=*" or "_-=*" or "!_-=*" or "==*" or "!=*";

    private static Expression? CombineExpressions(
        IEnumerable<Expression?> expressions,
        Func<Expression, Expression, BinaryExpression> combiner)
    {
        Expression? combined = null;
        foreach (var expression in expressions.Where(static expression => expression is not null))
        {
            var currentExpression = expression!;
            combined = combined is null
                ? currentExpression
                : combiner(combined, currentExpression);
        }

        return combined;
    }

    private static ValueParts ExpandValueParts(string rawValue)
    {
        var trimmed = rawValue.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return new ValueParts(ValueSeparator.None, [string.Empty]);

        if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
        {
            trimmed = trimmed[1..^1];
            var orParts = SplitTopLevel(trimmed, "|")
                .Select(part => part.Trim())
                .Where(part => part.Length > 0)
                .ToArray();

            if (orParts.Length > 1)
                return new ValueParts(ValueSeparator.Or, orParts);

            var andParts = SplitTopLevel(trimmed, ",")
                .Select(part => part.Trim())
                .Where(part => part.Length > 0)
                .ToArray();

            return andParts.Length > 1
                ? new ValueParts(ValueSeparator.And, andParts)
                : new ValueParts(ValueSeparator.None, andParts.Length == 0 ? [string.Empty] : andParts);
        }

        var valueOrParts = SplitTopLevel(trimmed, "|")
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .ToArray();

        return valueOrParts.Length > 1
            ? new ValueParts(ValueSeparator.Or, valueOrParts)
            : new ValueParts(ValueSeparator.None, [trimmed]);
    }

    private static IReadOnlyList<string> SplitTopLevel(string value, string separator)
    {
        if (string.IsNullOrEmpty(value))
            return [string.Empty];

        var segments = new List<string>();
        var current = new StringBuilder();
        var parenthesesDepth = 0;
        var bracketDepth = 0;
        var isEscaped = false;

        for (var index = 0; index < value.Length; index++)
        {
            var currentChar = value[index];

            if (isEscaped)
            {
                current.Append(currentChar);
                isEscaped = false;
                continue;
            }

            if (currentChar == '\\')
            {
                current.Append(currentChar);
                isEscaped = true;
                continue;
            }

            if (currentChar == '(')
                parenthesesDepth++;
            else if (currentChar == ')')
                parenthesesDepth--;
            else if (currentChar == '[')
                bracketDepth++;
            else if (currentChar == ']')
                bracketDepth--;

            if (parenthesesDepth == 0 &&
                bracketDepth == 0 &&
                MatchesSeparator(value, index, separator))
            {
                segments.Add(current.ToString());
                current.Clear();
                index += separator.Length - 1;
                continue;
            }

            current.Append(currentChar);
        }

        segments.Add(current.ToString());
        return segments;
    }

    private static bool MatchesSeparator(string value, int index, string separator)
    {
        if (index + separator.Length > value.Length)
            return false;

        for (var offset = 0; offset < separator.Length; offset++)
        {
            if (value[index + offset] != separator[offset])
                return false;
        }

        return true;
    }

    private static string StripWrappingParentheses(string value)
    {
        var candidate = value.Trim();
        while (candidate.Length >= 2 &&
               candidate[0] == '(' &&
               candidate[^1] == ')' &&
               EnclosesWholeExpression(candidate))
        {
            candidate = candidate[1..^1].Trim();
        }

        return candidate;
    }

    private static bool EnclosesWholeExpression(string value)
    {
        var depth = 0;
        var isEscaped = false;

        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];

            if (isEscaped)
            {
                isEscaped = false;
                continue;
            }

            if (current == '\\')
            {
                isEscaped = true;
                continue;
            }

            if (current == '(')
                depth++;
            else if (current == ')')
                depth--;

            if (depth == 0 && index < value.Length - 1)
                return false;
        }

        return depth == 0;
    }

    private static string UnescapeValue(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        var builder = new StringBuilder(value.Length);
        var isEscaped = false;

        foreach (var current in value)
        {
            if (isEscaped)
            {
                builder.Append(current);
                isEscaped = false;
                continue;
            }

            if (current == '\\')
            {
                isEscaped = true;
                continue;
            }

            builder.Append(current);
        }

        return builder.ToString();
    }

    [GeneratedRegex(SieveRegex, RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex CreateSieveRegex();

    private sealed record SievePropertyDescriptor(
        string RequestedName,
        string PropertyPath,
        Type PropertyType,
        IReadOnlyList<PathSegment> PathSegments,
        bool ContainsCollection,
        bool IsSearchable);

    private sealed record PathSegment(string Name, bool IsCollection);

    private sealed record ValueParts(ValueSeparator Separator, IReadOnlyList<string> Values) : IReadOnlyList<string>
    {
        public int Count => Values.Count;
        public string this[int index] => Values[index];
        public IEnumerator<string> GetEnumerator() => Values.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private enum ValueSeparator
    {
        None,
        And,
        Or
    }
}
