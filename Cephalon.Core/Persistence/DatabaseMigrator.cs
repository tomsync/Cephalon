using Microsoft.Extensions.Logging;

namespace Cephalon.Core.Persistence;

public sealed class DatabaseMigrator : IDatabaseMigrator
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IReadOnlyList<IDatabaseMigrationTarget> _targets;
    private readonly ILogger<DatabaseMigrator> _logger;

    public DatabaseMigrator(
        IServiceProvider serviceProvider,
        IEnumerable<IDatabaseMigrationTarget> targets,
        ILogger<DatabaseMigrator> logger)
    {
        _serviceProvider = serviceProvider;
        _targets = targets
            .OrderBy(target => target.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> MigrateAsync(DatabaseMigrationExecutionPlan plan, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var appliedTargets = new List<string>();

        foreach (var target in _targets)
        {
            if (!plan.IncludesTarget(target.Name))
                continue;

            if (!await target.CanApplyAsync(_serviceProvider, ct))
            {
                _logger.LogDebug("Skipping migrations for target {TargetName}.", target.Name);
                continue;
            }

            _logger.LogInformation(
                "Applying migrations for target {TargetName} using {DbContextType}.",
                target.Name,
                target.DbContextType.Name);

            await target.ApplyAsync(_serviceProvider, ct);
            appliedTargets.Add(target.Name);
        }

        return appliedTargets;
    }
}
