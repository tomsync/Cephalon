namespace Cephalon.Core.Multitenancy;

public static class TenantDatabaseRole
{
    public static string Normalize(string? databaseRole)
    {
        if (string.IsNullOrWhiteSpace(databaseRole))
            return string.Empty;

        var normalized = databaseRole.Trim().ToLowerInvariant();
        normalized = normalized
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);

        return normalized.EndsWith("db", StringComparison.Ordinal)
            ? normalized[..^2]
            : normalized;
    }

    public static bool Matches(string? left, string? right)
        => string.Equals(Normalize(left), Normalize(right), StringComparison.Ordinal);

    public static bool TryGetRoute(
        IReadOnlyDictionary<string, TenantDatabaseRoute> databaseRoutes,
        string databaseRole,
        out TenantDatabaseRoute databaseRoute)
    {
        ArgumentNullException.ThrowIfNull(databaseRoutes);

        if (databaseRoutes.TryGetValue(databaseRole, out databaseRoute!))
            return true;

        foreach (var candidate in databaseRoutes)
        {
            if (Matches(candidate.Key, databaseRole))
            {
                databaseRoute = candidate.Value;
                return true;
            }
        }

        databaseRoute = default!;
        return false;
    }
}
