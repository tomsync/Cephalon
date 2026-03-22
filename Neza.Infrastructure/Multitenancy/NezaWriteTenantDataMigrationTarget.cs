using Cephalon.Core.Contracts;
using Cephalon.Core.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Neza.Infrastructure.Persistence;
using Snowfake.ix;

namespace Neza.Infrastructure.Multitenancy;

internal sealed class NezaWriteTenantDataMigrationTarget : NezaTenantMigrationTargetBase<NezaWriteDbContext>
{
    private readonly OutboxOptions _outboxOptions;

    public NezaWriteTenantDataMigrationTarget(
        NezaTenantDbContextFactory dbContextFactory,
        IOptions<OutboxOptions> outboxOptions)
        : base(dbContextFactory)
    {
        _outboxOptions = outboxOptions.Value;
    }

    public override string DatabaseRole => "write";

    protected override NezaWriteDbContext CreateDbContext(TenantContext tenantContext)
        => DbContextFactory.CreateWriteDbContext(tenantContext);

    protected override async Task ClearTargetTenantDataAsync(NezaWriteDbContext targetDbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        await DeleteTenantDataCoreAsync(targetDbContext, tenantId, cancellationToken);
    }

    protected override async Task CopyTenantDataAsync(
        NezaWriteDbContext sourceDbContext,
        NezaWriteDbContext targetDbContext,
        Sfid tenantId,
        CancellationToken cancellationToken)
    {
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<Role>(), targetDbContext.Set<Role>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<User>(), targetDbContext.Set<User>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<UserProfile>(), targetDbContext.Set<UserProfile>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<UserClaim>(), targetDbContext.Set<UserClaim>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<RoleClaim>(), targetDbContext.Set<RoleClaim>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<UserLogin>(), targetDbContext.Set<UserLogin>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<UserToken>(), targetDbContext.Set<UserToken>(), cancellationToken);
        await CopySetAsync(sourceDbContext, targetDbContext, sourceDbContext.Set<UserRole>(), targetDbContext.Set<UserRole>(), cancellationToken);

        if (_outboxOptions.Provider == OutboxProvider.EfCoreSameDb)
        {
            var outboxMessages = await NezaTenantMigrationSupport
                .FilterOutboxByTenant(sourceDbContext.Set<OutboxMessageEntity>().AsNoTracking(), tenantId)
                .ToListAsync(cancellationToken);

            if (outboxMessages.Count > 0)
            {
                targetDbContext.Set<OutboxMessageEntity>().AddRange(outboxMessages);
                await targetDbContext.SaveChangesAsync(cancellationToken);
                targetDbContext.ChangeTracker.Clear();
            }
        }
    }

    protected override async Task DeleteSourceTenantDataAsync(NezaWriteDbContext sourceDbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        await DeleteTenantDataCoreAsync(sourceDbContext, tenantId, cancellationToken);
    }

    private async Task DeleteTenantDataCoreAsync(NezaWriteDbContext dbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        if (_outboxOptions.Provider == OutboxProvider.EfCoreSameDb)
        {
            await NezaTenantMigrationSupport
                .FilterOutboxByTenant(dbContext.Set<OutboxMessageEntity>(), tenantId)
                .ExecuteDeleteAsync(cancellationToken);
        }

        await dbContext.Set<UserRole>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<UserToken>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<UserLogin>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<UserClaim>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<RoleClaim>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<UserProfile>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<User>().ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<Role>().ExecuteDeleteAsync(cancellationToken);
    }

    private static async Task CopySetAsync<TEntity>(
        NezaWriteDbContext sourceDbContext,
        NezaWriteDbContext targetDbContext,
        IQueryable<TEntity> sourceQuery,
        DbSet<TEntity> targetSet,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var entities = await sourceQuery.AsNoTracking().ToListAsync(cancellationToken);
        if (entities.Count == 0)
            return;

        targetSet.AddRange(entities);
        await targetDbContext.SaveChangesAsync(cancellationToken);
        targetDbContext.ChangeTracker.Clear();
    }
}
