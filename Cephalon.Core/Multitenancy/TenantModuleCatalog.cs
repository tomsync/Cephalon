using System.Collections.Frozen;

namespace Cephalon.Core.Multitenancy;

public static class TenantModuleCatalog
{
    public const string Platform = "platform";
    public const string Identity = "identity";
    public const string Catalog = "catalog";
    public const string ProjectManagement = "project_management";
    public const string Inventory = "inventory";
    public const string Warehouse = "warehouse";
    public const string Procurement = "procurement";
    public const string Sales = "sales";
    public const string Payments = "payments";
    public const string Pos = "pos";
    public const string Commerce = "commerce";
    public const string Logistics = "logistics";
    public const string Delivery = "delivery";
    public const string Marketing = "marketing";
    public const string Manufacturing = "manufacturing";
    public const string Service = "service";
    public const string Crm = "crm";
    public const string Hr = "hr";
    public const string Finance = "finance";
    public const string Calendar = "calendar";
    public const string Reporting = "reporting";

    private static readonly FrozenDictionary<string, TenantModuleDefinition> s_modules = BuildModules();

    public static IReadOnlyCollection<TenantModuleDefinition> All => s_modules.Values;

    public static string Normalize(string? moduleKey)
        => string.IsNullOrWhiteSpace(moduleKey)
            ? string.Empty
            : moduleKey.Trim().ToLowerInvariant();

    public static bool IsKnown(string? moduleKey)
        => s_modules.ContainsKey(Normalize(moduleKey));

    public static bool TryGet(string? moduleKey, out TenantModuleDefinition? module)
        => s_modules.TryGetValue(Normalize(moduleKey), out module);

    public static TenantModuleDefinition GetRequired(string moduleKey)
        => s_modules.TryGetValue(Normalize(moduleKey), out var module)
            ? module
            : throw new KeyNotFoundException($"Unknown tenant module '{moduleKey}'.");

    public static IReadOnlySet<string> ExpandWithDependencies(IEnumerable<string> moduleKeys)
    {
        ArgumentNullException.ThrowIfNull(moduleKeys);

        var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var moduleKey in moduleKeys)
        {
            AddModuleWithDependencies(expanded, Normalize(moduleKey));
        }

        return expanded;
    }

    public static IReadOnlyList<string> FindMissingDependencies(IEnumerable<string> moduleKeys)
    {
        ArgumentNullException.ThrowIfNull(moduleKeys);

        var normalized = moduleKeys
            .Select(Normalize)
            .Where(static key => !string.IsNullOrWhiteSpace(key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var moduleKey in normalized)
        {
            if (!s_modules.TryGetValue(moduleKey, out var module))
                continue;

            foreach (var dependency in module.dependencies)
            {
                if (!normalized.Contains(dependency))
                    missing.Add(dependency);
            }
        }

        return missing.OrderBy(static key => key, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static FrozenDictionary<string, TenantModuleDefinition> BuildModules()
    {
        var modules = new[]
        {
            Create(Platform, "Platform", enabledByDefault: true, isFoundation: true),
            Create(Identity, "Identity", enabledByDefault: true, isFoundation: true, Platform),
            Create(Catalog, "Catalog", enabledByDefault: true, isFoundation: true, Platform),
            Create(Crm, "CRM", enabledByDefault: false, isFoundation: false, Platform),
            Create(Calendar, "Calendar", enabledByDefault: false, isFoundation: false, Platform),
            Create(ProjectManagement, "Project Management", enabledByDefault: false, isFoundation: false, Identity, Calendar),
            Create(Finance, "Finance", enabledByDefault: false, isFoundation: false, Platform),
            Create(Hr, "HR", enabledByDefault: false, isFoundation: false, Platform),
            Create(Inventory, "Inventory", enabledByDefault: false, isFoundation: false, Catalog),
            Create(Warehouse, "Warehouse", enabledByDefault: false, isFoundation: false, Inventory),
            Create(Procurement, "Procurement", enabledByDefault: false, isFoundation: false, Catalog, Inventory, Warehouse),
            Create(Sales, "Sales", enabledByDefault: false, isFoundation: false, Catalog, Crm),
            Create(Payments, "Payments", enabledByDefault: false, isFoundation: false, Sales),
            Create(Pos, "POS", enabledByDefault: false, isFoundation: false, Sales, Payments),
            Create(Commerce, "Commerce", enabledByDefault: false, isFoundation: false, Sales, Payments),
            Create(Logistics, "Logistics", enabledByDefault: false, isFoundation: false, Sales, Inventory, Warehouse),
            Create(Delivery, "Delivery", enabledByDefault: false, isFoundation: false, Logistics),
            Create(Marketing, "Marketing", enabledByDefault: false, isFoundation: false, Crm),
            Create(Manufacturing, "Manufacturing", enabledByDefault: false, isFoundation: false, Catalog, Inventory, Warehouse),
            Create(Service, "Service", enabledByDefault: false, isFoundation: false, Catalog, Crm, Calendar),
            Create(Reporting, "Reporting", enabledByDefault: false, isFoundation: false, Platform)
        };

        return modules.ToFrozenDictionary(static module => module.module_key, StringComparer.OrdinalIgnoreCase);
    }

    private static TenantModuleDefinition Create(
        string moduleKey,
        string displayName,
        bool enabledByDefault,
        bool isFoundation,
        params string[] dependencies)
    {
        return new TenantModuleDefinition(
            module_key: moduleKey,
            display_name: displayName,
            enabled_by_default: enabledByDefault,
            is_foundation: isFoundation,
            dependencies: dependencies
                .Select(Normalize)
                .Where(static key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static key => key, StringComparer.OrdinalIgnoreCase)
                .ToArray());
    }

    private static void AddModuleWithDependencies(ISet<string> expanded, string moduleKey)
    {
        if (string.IsNullOrWhiteSpace(moduleKey))
            return;

        if (!s_modules.TryGetValue(moduleKey, out var module))
            return;

        if (!expanded.Add(module.module_key))
            return;

        foreach (var dependency in module.dependencies)
        {
            AddModuleWithDependencies(expanded, dependency);
        }
    }
}
