using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cephalon.Core.Persistence;

public static class DatabaseMigrationServiceCollectionExtensions
{
    public static IServiceCollection AddDatabaseMigrationOrchestration(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IDatabaseMigrator, DatabaseMigrator>();
        return services;
    }

    public static IServiceCollection AddEfCoreMigrationTarget<TContext>(
        this IServiceCollection services,
        string name,
        Func<IServiceProvider, bool>? canApply = null)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDatabaseMigrationTarget>(
            new EfCoreDatabaseMigrationTarget<TContext>(name, canApply)));

        return services;
    }
}
