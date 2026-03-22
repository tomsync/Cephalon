using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions;
using Cephalon.Extensions.Entities;
using Cephalon.Extensions.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using MongoDB.EntityFrameworkCore.Extensions;
using Snowfake.ix.Abstractions;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Cephalon.Core.Infrastructures;

internal static class RecordHistoryCaptureOperations
{
    private static readonly JsonSerializerOptions s_jsonSerializerOptions = new(JsonSerializerDefaults.Web);

    static RecordHistoryCaptureOperations()
    {
        s_jsonSerializerOptions.AddCephalonDefaults();
    }

    public static IReadOnlyList<RecordHistoryEntry> CapturePendingEntries(
        DbContext dbContext,
        string? actorId,
        string? ambientTenantId)
    {
        var entries = new List<RecordHistoryEntry>();
        var correlationId = Activity.Current?.TraceId.ToString();

        foreach (var entry in dbContext.ChangeTracker.Entries())
        {
            if (!ShouldCapture(entry))
                continue;

            var action = ResolveAction(entry);
            var entityType = entry.Metadata.ClrType;
            var tenantId = ResolveTenantId(entry, ambientTenantId);
            var changedColumns = ResolveChangedColumns(entry, action);

            entries.Add(new RecordHistoryEntry(
                id: GuidGenerator.NewGuid(),
                occurred_at: DateTimeOffset.UtcNow,
                action: FormatAction(action),
                entity_name: entityType.Name,
                entity_type: entityType.FullName ?? entityType.Name,
                object_name: ResolveObjectName(entry.Metadata),
                record_key: ResolveRecordKey(entry),
                partition_key: ResolvePartitionKey(entityType, tenantId),
                tenant_id: tenantId,
                actor_id: actorId,
                correlation_id: correlationId,
                before_json: ResolveBeforeSnapshot(entry, action),
                after_json: ResolveAfterSnapshot(entry, action),
                changed_columns_json: changedColumns.Count == 0
                    ? null
                    : JsonSerializer.Serialize(changedColumns, s_jsonSerializerOptions)));
        }

        return entries;
    }

    private static bool ShouldCapture(EntityEntry entry)
    {
        if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            return false;

        if (entry.Metadata.IsOwned())
            return false;

        if (entry.Metadata.FindPrimaryKey() is null)
            return false;

        return !Attribute.IsDefined(entry.Metadata.ClrType, typeof(ExcludeRecordHistoryAttribute), inherit: true);
    }

    private static RecordHistoryAction ResolveAction(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
            return RecordHistoryAction.Create;

        if (entry.State == EntityState.Deleted)
            return RecordHistoryAction.Delete;

        if (entry.Entity is IAuditableEntity)
        {
            var deletedAtProperty = entry.Properties.FirstOrDefault(property => property.Metadata.Name == nameof(IAuditableEntity.deleted_at));
            if (deletedAtProperty is not null && deletedAtProperty.IsModified)
            {
                var originalValue = ToNullableDateTimeOffset(deletedAtProperty.OriginalValue);
                var currentValue = ToNullableDateTimeOffset(deletedAtProperty.CurrentValue);

                if (!originalValue.HasValue && currentValue.HasValue)
                    return RecordHistoryAction.Delete;

                if (originalValue.HasValue && !currentValue.HasValue)
                    return RecordHistoryAction.Restore;
            }
        }

        return RecordHistoryAction.Update;
    }

    private static string? ResolveTenantId(EntityEntry entry, string? ambientTenantId)
    {
        if (entry.Entity is ITenantOwnedEntity tenantOwnedEntity)
        {
            var tenantId = tenantOwnedEntity.tenant_id.ToString();
            if (!string.IsNullOrWhiteSpace(tenantId) && tenantId != "0")
                return tenantId;
        }

        return string.IsNullOrWhiteSpace(ambientTenantId) ? null : ambientTenantId;
    }

    private static string ResolveRecordKey(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null)
            return string.Empty;

        var values = key.Properties
            .Select(property => new KeyValuePair<string, object?>(
                property.Name,
                NormalizeValue(ResolvePropertyValue(entry, property.Name, preferOriginal: entry.State == EntityState.Deleted))))
            .ToArray();

        if (values.Length == 1)
            return ConvertToInvariantString(values[0].Value);

        return JsonSerializer.Serialize(
            values.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal),
            s_jsonSerializerOptions);
    }

    private static string ResolvePartitionKey(Type entityType, string? tenantId)
        => string.IsNullOrWhiteSpace(tenantId)
            ? entityType.FullName ?? entityType.Name
            : string.Concat(tenantId, "|", entityType.FullName ?? entityType.Name);

    private static string ResolveObjectName(IReadOnlyEntityType entityType)
    {
        var collectionName = entityType.GetCollectionName();
        if (!string.IsNullOrWhiteSpace(collectionName))
            return collectionName!;

        var containerName = entityType.GetContainer();
        if (!string.IsNullOrWhiteSpace(containerName))
            return containerName!;

        var tableName = entityType.GetTableName();
        if (!string.IsNullOrWhiteSpace(tableName))
            return tableName!;

        return entityType.ClrType.Name;
    }

    private static IReadOnlyList<string> ResolveChangedColumns(EntityEntry entry, RecordHistoryAction action)
    {
        if (entry.State == EntityState.Added)
        {
            return entry.Properties
                .Select(property => property.Metadata.Name)
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToArray();
        }

        if (entry.State == EntityState.Deleted)
        {
            return entry.Properties
                .Select(property => property.Metadata.Name)
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToArray();
        }

        var changedColumns = entry.Properties
            .Where(property => property.IsModified || action is RecordHistoryAction.Delete or RecordHistoryAction.Restore)
            .Select(property => property.Metadata.Name)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();

        return changedColumns;
    }

    private static string? ResolveBeforeSnapshot(EntityEntry entry, RecordHistoryAction action)
    {
        if (entry.State == EntityState.Added)
            return null;

        if (action == RecordHistoryAction.Restore
            || action == RecordHistoryAction.Delete
            || entry.State is EntityState.Modified or EntityState.Deleted)
        {
            return SerializeSnapshot(entry, preferOriginal: true);
        }

        return null;
    }

    private static string? ResolveAfterSnapshot(EntityEntry entry, RecordHistoryAction action)
    {
        if (entry.State == EntityState.Deleted)
            return null;

        return action switch
        {
            RecordHistoryAction.Create => SerializeSnapshot(entry, preferOriginal: false),
            RecordHistoryAction.Update => SerializeSnapshot(entry, preferOriginal: false),
            RecordHistoryAction.Delete => SerializeSnapshot(entry, preferOriginal: false),
            RecordHistoryAction.Restore => SerializeSnapshot(entry, preferOriginal: false),
            _ => SerializeSnapshot(entry, preferOriginal: false)
        };
    }

    private static string SerializeSnapshot(EntityEntry entry, bool preferOriginal)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            values[property.Metadata.Name] = NormalizeValue(ResolvePropertyValue(entry, property.Metadata.Name, preferOriginal));
        }

        return JsonSerializer.Serialize(values, s_jsonSerializerOptions);
    }

    private static object? ResolvePropertyValue(EntityEntry entry, string propertyName, bool preferOriginal)
    {
        var propertyEntry = entry.Property(propertyName);
        return preferOriginal
            ? propertyEntry.OriginalValue
            : propertyEntry.CurrentValue;
    }

    private static object? NormalizeValue(object? value)
    {
        if (value is null)
            return null;

        return value switch
        {
            string stringValue => stringValue,
            Guid guidValue => guidValue,
            DateTime dateTimeValue => dateTimeValue,
            DateTimeOffset dateTimeOffsetValue => dateTimeOffsetValue,
            DateOnly dateOnlyValue => dateOnlyValue,
            TimeOnly timeOnlyValue => timeOnlyValue,
            TimeSpan timeSpanValue => timeSpanValue,
            bool boolValue => boolValue,
            byte byteValue => byteValue,
            sbyte sbyteValue => sbyteValue,
            short shortValue => shortValue,
            ushort ushortValue => ushortValue,
            int intValue => intValue,
            uint uintValue => uintValue,
            long longValue => longValue,
            ulong ulongValue => ulongValue,
            float floatValue => floatValue,
            double doubleValue => doubleValue,
            decimal decimalValue => decimalValue,
            Enum enumValue => enumValue.ToString(),
            _ when ImplementsSfid(value.GetType()) => value.ToString(),
            _ => value.ToString()
        };
    }

    private static bool ImplementsSfid(Type type)
        => type.GetInterfaces().Any(interfaceType =>
            interfaceType.IsGenericType
            && interfaceType.GetGenericTypeDefinition() == typeof(ISfid<>));

    private static string ConvertToInvariantString(object? value)
        => value switch
        {
            null => string.Empty,
            string stringValue => stringValue,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };

    private static string FormatAction(RecordHistoryAction action)
        => action switch
        {
            RecordHistoryAction.Create => "create",
            RecordHistoryAction.Update => "update",
            RecordHistoryAction.Delete => "delete",
            RecordHistoryAction.Restore => "restore",
            _ => "other"
        };

    private static DateTimeOffset? ToNullableDateTimeOffset(object? value)
        => value switch
        {
            null => null,
            DateTimeOffset dateTimeOffsetValue => dateTimeOffsetValue,
            _ => null
        };
}
