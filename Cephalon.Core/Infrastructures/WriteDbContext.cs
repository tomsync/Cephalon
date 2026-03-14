using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Cephalon.Core.Infrastructures;

public class WriteDbContext : DbContext
{
    private readonly IAbacContext _abacContext;
    private readonly IRecordRule[] _recordRules;

    public WriteDbContext(
        DbContextOptions<WriteDbContext> options,
        IEnumerable<IRecordRule>? recordRules = null,
        IAbacContext? abacContext = null) : base(options)
    {
        _recordRules = recordRules?.ToArray() ?? [];
        _abacContext = abacContext ?? SystemAbacContext.Instance;
    }

    public IAbacContext Abac => _abacContext;

    public DbSet<OutboxMessageEntity> Outbox => Set<OutboxMessageEntity>();
    // DbSets อื่น ๆ...

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        if (_recordRules.Length == 0)
            return;

        foreach (var group in _recordRules.GroupBy(r => r.EntityType))
        {
            var filters = group.Select(r => r.BuildFilter(_abacContext)).ToArray();
            if (filters.Length == 0)
                continue;

            var combined = CombineFilters(filters);
            modelBuilder.Entity(group.Key).HasQueryFilter(combined);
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

    private sealed class ParameterReplaceVisitor(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == source ? target : base.VisitParameter(node);
    }
}


/// -------------- Example Record Rule ----------------
//public sealed class DocumentTenantRule : RecordRule<Document>
//{
//    public override Expression<Func<Document, bool>> BuildFilter(IAbacContext context)
//        => doc => context.IsSystem || doc.TenantId == context.TenantId;
//}
//builder.Services.AddScoped<IRecordRule, DocumentTenantRule>();
