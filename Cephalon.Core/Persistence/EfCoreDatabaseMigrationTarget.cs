using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Persistence;

public sealed class EfCoreDatabaseMigrationTarget<TContext> : IDatabaseMigrationTarget
    where TContext : DbContext
{
    private readonly Func<IServiceProvider, bool> _canApply;

    public EfCoreDatabaseMigrationTarget(string name, Func<IServiceProvider, bool>? canApply = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        _canApply = canApply ?? (_ => true);
    }

    public string Name { get; }

    public Type DbContextType => typeof(TContext);

    public ValueTask<bool> CanApplyAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        return ValueTask.FromResult(_canApply(serviceProvider));
    }

    public async Task ApplyAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var dbContext = serviceProvider.GetRequiredService<TContext>();
        await dbContext.Database.MigrateAsync(ct);
    }
}
