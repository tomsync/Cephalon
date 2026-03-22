using Cephalon.Core.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;
using Neza.Infrastructure.Persistence;
using Snowfake.ix;

namespace Neza.Infrastructure.Multitenancy;

internal sealed class NezaReadTenantDataMigrationTarget : NezaTenantMigrationTargetBase<NezaReadDbContext>
{
    public NezaReadTenantDataMigrationTarget(NezaTenantDbContextFactory dbContextFactory)
        : base(dbContextFactory)
    {
    }

    public override string DatabaseRole => "read";

    protected override NezaReadDbContext CreateDbContext(TenantContext tenantContext)
        => DbContextFactory.CreateReadDbContext(tenantContext);

    protected override async Task ClearTargetTenantDataAsync(NezaReadDbContext targetDbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        await targetDbContext.Set<UserProfile>().ExecuteDeleteAsync(cancellationToken);
        await targetDbContext.Set<User>().ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task CopyTenantDataAsync(
        NezaReadDbContext sourceDbContext,
        NezaReadDbContext targetDbContext,
        Sfid tenantId,
        CancellationToken cancellationToken)
    {
        var users = await sourceDbContext.Set<User>().AsNoTracking().ToListAsync(cancellationToken);
        if (users.Count > 0)
        {
            targetDbContext.Set<User>().AddRange(users);
            await targetDbContext.SaveChangesAsync(cancellationToken);
            targetDbContext.ChangeTracker.Clear();
        }

        var profiles = await sourceDbContext.Set<UserProfile>().AsNoTracking().ToListAsync(cancellationToken);
        if (profiles.Count > 0)
        {
            targetDbContext.Set<UserProfile>().AddRange(profiles);
            await targetDbContext.SaveChangesAsync(cancellationToken);
            targetDbContext.ChangeTracker.Clear();
        }
    }

    protected override async Task DeleteSourceTenantDataAsync(NezaReadDbContext sourceDbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        await sourceDbContext.Set<UserProfile>().ExecuteDeleteAsync(cancellationToken);
        await sourceDbContext.Set<User>().ExecuteDeleteAsync(cancellationToken);
    }
}
