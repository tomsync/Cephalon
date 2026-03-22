using Cephalon.Core.Contracts;
using Cephalon.Core.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Neza.Infrastructure.Persistence;
using Snowfake.ix;

namespace Neza.Infrastructure.Multitenancy;

internal sealed class NezaOutboxTenantDataMigrationTarget : NezaTenantMigrationTargetBase<NezaOutboxDbContext>
{
    private readonly OutboxOptions _outboxOptions;

    public NezaOutboxTenantDataMigrationTarget(
        NezaTenantDbContextFactory dbContextFactory,
        IOptions<OutboxOptions> outboxOptions)
        : base(dbContextFactory)
    {
        _outboxOptions = outboxOptions.Value;
    }

    public override string DatabaseRole => "outbox";

    protected override NezaOutboxDbContext CreateDbContext(TenantContext tenantContext)
        => DbContextFactory.CreateOutboxDbContext(tenantContext);

    public override async Task EnsureSchemaAsync(TenantContext tenantContext, CancellationToken cancellationToken)
    {
        if (_outboxOptions.Provider != OutboxProvider.EfCoreSeparateDb)
            return;

        await base.EnsureSchemaAsync(tenantContext, cancellationToken);
    }

    protected override async Task ClearTargetTenantDataAsync(NezaOutboxDbContext targetDbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        if (_outboxOptions.Provider != OutboxProvider.EfCoreSeparateDb)
            return;

        await NezaTenantMigrationSupport
            .FilterOutboxByTenant(targetDbContext.Set<OutboxMessageEntity>(), tenantId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task CopyTenantDataAsync(
        NezaOutboxDbContext sourceDbContext,
        NezaOutboxDbContext targetDbContext,
        Sfid tenantId,
        CancellationToken cancellationToken)
    {
        if (_outboxOptions.Provider != OutboxProvider.EfCoreSeparateDb)
            return;

        var outboxMessages = await NezaTenantMigrationSupport
            .FilterOutboxByTenant(sourceDbContext.Set<OutboxMessageEntity>().AsNoTracking(), tenantId)
            .ToListAsync(cancellationToken);
        if (outboxMessages.Count == 0)
            return;

        targetDbContext.Set<OutboxMessageEntity>().AddRange(outboxMessages);
        await targetDbContext.SaveChangesAsync(cancellationToken);
        targetDbContext.ChangeTracker.Clear();
    }

    protected override async Task DeleteSourceTenantDataAsync(NezaOutboxDbContext sourceDbContext, Sfid tenantId, CancellationToken cancellationToken)
    {
        if (_outboxOptions.Provider != OutboxProvider.EfCoreSeparateDb)
            return;

        await NezaTenantMigrationSupport
            .FilterOutboxByTenant(sourceDbContext.Set<OutboxMessageEntity>(), tenantId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
