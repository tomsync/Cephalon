using Cephalon.Core.Models.Settings;

namespace Cephalon.Core.Persistence;

public sealed record DatabaseMigrationExecutionPlan(
    bool ShouldApply,
    bool ExitAfterApply,
    IReadOnlyList<string> IncludedTargets)
{
    public bool IncludesTarget(string targetName)
    {
        if (!ShouldApply || string.IsNullOrWhiteSpace(targetName))
            return false;

        return IncludedTargets.Any(candidate => string.Equals(candidate, targetName, StringComparison.OrdinalIgnoreCase));
    }

    public static DatabaseMigrationExecutionPlan From(DatabaseMigrationSettings settings, string[] args)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var migrateArgument = args.FirstOrDefault(arg => arg.StartsWith("--migrate", StringComparison.OrdinalIgnoreCase));
        if (migrateArgument is null && !settings.ApplyOnStartup)
            return Disabled;

        var includedTargets = ResolveTargets(settings, migrateArgument);

        return new DatabaseMigrationExecutionPlan(
            ShouldApply: true,
            ExitAfterApply: !string.IsNullOrWhiteSpace(migrateArgument) && settings.ExitAfterApply,
            IncludedTargets: includedTargets);
    }

    public static DatabaseMigrationExecutionPlan Disabled { get; } = new(
        ShouldApply: false,
        ExitAfterApply: false,
        IncludedTargets: []);

    private static IReadOnlyList<string> ResolveTargets(DatabaseMigrationSettings settings, string? migrateArgument)
    {
        if (!string.IsNullOrWhiteSpace(migrateArgument))
        {
            var splitIndex = migrateArgument.IndexOf('=', StringComparison.Ordinal);
            if (splitIndex > 0 && splitIndex < migrateArgument.Length - 1)
            {
                var requestedTargets = migrateArgument[(splitIndex + 1)..]
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                return NormalizeTargets(requestedTargets);
            }
        }

        if (settings.Targets is { Count: > 0 })
            return NormalizeTargets(settings.Targets);

        return ResolveLegacyTargets(settings);
    }

    private static IReadOnlyList<string> ResolveLegacyTargets(DatabaseMigrationSettings settings)
    {
        var targets = new List<string>();

        if (settings.IncludeWriteDatabase)
            targets.Add("write");

        if (settings.IncludeReadDatabase)
            targets.Add("read");

        if (settings.IncludeOutboxDatabase)
            targets.Add("outbox");

        return targets;
    }

    private static IReadOnlyList<string> NormalizeTargets(IEnumerable<string> targets)
    {
        return targets
            .Where(target => !string.IsNullOrWhiteSpace(target))
            .Select(target => target.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
