using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Cephalon.Core.Infrastructures;

public partial class WriteDbContext : AuditableDbContextBase<WriteDbContext>
{
    private readonly IRecordRule[] _recordRules;

    public WriteDbContext(
        DbContextOptions<WriteDbContext> options,
        IEnumerable<IRecordRule>? recordRules = null,
        IAbacContext? abacContext = null,
        IRecordHistoryDispatcher? recordHistoryDispatcher = null,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null)
        : base(options, abacContext, recordHistoryDispatcher, tenantContextAccessor, multiTenancySettings)
    {
        _recordRules = recordRules?.ToArray() ?? [];
    }

    protected WriteDbContext(
        DbContextOptions options,
        IEnumerable<IRecordRule>? recordRules = null,
        IAbacContext? abacContext = null,
        IRecordHistoryDispatcher? recordHistoryDispatcher = null,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null)
        : base(options, abacContext, recordHistoryDispatcher, tenantContextAccessor, multiTenancySettings)
    {
        _recordRules = recordRules?.ToArray() ?? [];
    }

    public IAbacContext Abac => CurrentAbacContext;
    public DbSet<OutboxMessageEntity> Outbox => Set<OutboxMessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ThrowIfDocumentDatabaseProviderIsConfigured(nameof(WriteDbContext));
        OutboxModelConfiguration.Configure(modelBuilder);
        OnModelCreatingPartial(modelBuilder);

        var entityFilters = new Dictionary<Type, List<LambdaExpression>>();

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Select(x => x.ClrType))
        {
            var tenantFilter = BuildTenantFilter(entityType);
            if (tenantFilter is not null)
                AddFilter(entityFilters, entityType, tenantFilter);
        }

        foreach (var group in _recordRules.GroupBy(r => r.EntityType))
        {
            foreach (var filter in group.Select(r => r.BuildFilter(CurrentAbacContext)))
            {
                AddFilter(entityFilters, group.Key, filter);
            }
        }

        foreach (var filterEntry in entityFilters.Where(x => x.Value.Count > 0))
        {
            var combined = CombineFilters(filterEntry.Value);
            modelBuilder.Entity(filterEntry.Key).HasQueryFilter(combined);
        }
    }

    private static LambdaExpression CombineFilters(IReadOnlyList<LambdaExpression> filters)
    {
        var parameter = Expression.Parameter(filters[0].Parameters[0].Type, "e");
        Expression? body = null;

        foreach (var filter in filters)
        {
            var replaced = new ParameterReplaceVisitor(filter.Parameters[0], parameter).Visit(filter.Body)!;
            body = body is null ? replaced : Expression.AndAlso(body, replaced);
        }

        return Expression.Lambda(body!, parameter);
    }

    private static void AddFilter(
        IDictionary<Type, List<LambdaExpression>> entityFilters,
        Type entityType,
        LambdaExpression filter)
    {
        if (!entityFilters.TryGetValue(entityType, out var filters))
        {
            filters = [];
            entityFilters[entityType] = filters;
        }

        filters.Add(filter);
    }

    private sealed class ParameterReplaceVisitor(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
            => node == source ? target : base.VisitParameter(node);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
