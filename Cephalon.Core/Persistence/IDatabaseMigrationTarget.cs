namespace Cephalon.Core.Persistence;

public interface IDatabaseMigrationTarget
{
    string Name { get; }

    Type DbContextType { get; }

    ValueTask<bool> CanApplyAsync(IServiceProvider serviceProvider, CancellationToken ct = default);

    Task ApplyAsync(IServiceProvider serviceProvider, CancellationToken ct = default);
}
