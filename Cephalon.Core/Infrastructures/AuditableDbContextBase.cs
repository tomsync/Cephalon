using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Contracts;
using Cephalon.Extensions.Entities;
using Microsoft.EntityFrameworkCore;
using Snowfake.ef;
using Snowfake.ix;

namespace Cephalon.Core.Infrastructures;

public abstract class AuditableDbContextBase<TContext> : CephalonDbContextBase<TContext>
    where TContext : DbContext
{
    private readonly IRecordHistoryDispatcher? _recordHistoryDispatcher;

    protected AuditableDbContextBase(
        DbContextOptions options,
        IAbacContext? abacContext = null,
        IRecordHistoryDispatcher? recordHistoryDispatcher = null,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null)
        : base(options, tenantContextAccessor, multiTenancySettings)
    {
        CurrentAbacContext = abacContext ?? SystemAbacContext.Instance;
        _recordHistoryDispatcher = recordHistoryDispatcher;
    }

    protected IAbacContext CurrentAbacContext { get; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        this.AssignSnowfakeKeys();
        ApplyAuditTrail();
        var pendingHistoryEntries = CaptureRecordHistoryEntries();
        var affectedRows = base.SaveChanges(acceptAllChangesOnSuccess);
        DispatchRecordHistory(pendingHistoryEntries);
        return affectedRows;
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        this.AssignSnowfakeKeys();
        ApplyAuditTrail();
        var pendingHistoryEntries = CaptureRecordHistoryEntries();
        return SaveChangesWithHistoryAsync(pendingHistoryEntries, acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyAuditTrail()
    {
        var utcNow = DateTimeOffset.UtcNow;
        var actorId = ResolveActorId();
        var tenantId = current_tenant_id;

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.created_at == default)
                        entry.Entity.created_at = utcNow;

                    if (string.IsNullOrWhiteSpace(entry.Entity.created_by))
                        entry.Entity.created_by = actorId;
                    break;

                case EntityState.Modified:
                    entry.Property(nameof(IAuditableEntity.created_at)).IsModified = false;
                    entry.Property(nameof(IAuditableEntity.created_by)).IsModified = false;
                    entry.Entity.updated_at = utcNow;
                    entry.Entity.updated_by = actorId;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ITenantOwnedEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added when tenantId.HasValue && entry.Entity.tenant_id == default(Sfid):
                    entry.Entity.tenant_id = tenantId.Value;
                    break;

                case EntityState.Modified:
                    entry.Property(nameof(ITenantOwnedEntity.tenant_id)).IsModified = false;
                    break;
            }
        }
    }

    private string? ResolveActorId()
    {
        if (CurrentAbacContext.IsSystem)
            return "system";

        return string.IsNullOrWhiteSpace(CurrentAbacContext.UserId)
            ? null
            : CurrentAbacContext.UserId;
    }

    private async Task<int> SaveChangesWithHistoryAsync(
        IReadOnlyList<RecordHistoryEntry> pendingHistoryEntries,
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken)
    {
        var affectedRows = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        DispatchRecordHistory(pendingHistoryEntries);
        return affectedRows;
    }

    private IReadOnlyList<RecordHistoryEntry> CaptureRecordHistoryEntries()
    {
        if (_recordHistoryDispatcher is null)
            return Array.Empty<RecordHistoryEntry>();

        return RecordHistoryCaptureOperations.CapturePendingEntries(
            this,
            ResolveActorId(),
            current_tenant_id?.ToString());
    }

    private void DispatchRecordHistory(IReadOnlyList<RecordHistoryEntry> pendingHistoryEntries)
    {
        if (_recordHistoryDispatcher is null || pendingHistoryEntries.Count == 0)
            return;

        _recordHistoryDispatcher.Enqueue(pendingHistoryEntries);
    }
}
