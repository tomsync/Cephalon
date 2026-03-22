namespace Cephalon.Core.Persistence;

public interface IDatabaseMigrator
{
    Task<IReadOnlyList<string>> MigrateAsync(DatabaseMigrationExecutionPlan plan, CancellationToken ct = default);
}
