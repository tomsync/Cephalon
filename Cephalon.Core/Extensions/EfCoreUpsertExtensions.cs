using Cephalon.Core.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using System.Linq.Expressions;

namespace Cephalon.Core.Extensions;

/// <summary>
/// Provides reusable EF Core upsert helpers for Wolverine handler and repository workflows.
/// </summary>
public static class EfCoreUpsertExtensions
{
    /// <summary>
    /// Upserts an entity by using a tracked entity fallback for all providers and an optional set-based update fast path for relational providers.
    /// </summary>
    /// <remarks>
    /// The update fast path executes immediately in the current transaction and bypasses the change tracker.
    /// The create path only stages an <c>Add</c> operation, so callers still need their normal unit-of-work <c>SaveChangesAsync</c>.
    /// Keep a unique index on the business key behind <paramref name="matchExpression"/> so concurrent inserts fail deterministically.
    /// </remarks>
    public static Task<EfCoreUpsertResult<TEntity>> UpsertAsync<TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>> matchExpression,
        Func<TEntity> create,
        Action<TEntity> update,
        Action<UpdateSettersBuilder<TEntity>>? setBasedUpdateExpression = null,
        EfCoreUpsertOptions? options = null,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(update);

        return dbSet.UpsertAsync(
            matchExpression,
            _ => ValueTask.FromResult(create()),
            (entity, ct) =>
            {
                update(entity);
                return ValueTask.CompletedTask;
            },
            setBasedUpdateExpression,
            options,
            cancellationToken);
    }

    /// <summary>
    /// Upserts an entity by using a tracked entity fallback for all providers and an optional set-based update fast path for relational providers.
    /// </summary>
    /// <remarks>
    /// The update fast path executes immediately in the current transaction and bypasses the change tracker.
    /// The create path only stages an <c>Add</c> operation, so callers still need their normal unit-of-work <c>SaveChangesAsync</c>.
    /// Keep a unique index on the business key behind <paramref name="matchExpression"/> so concurrent inserts fail deterministically.
    /// </remarks>
    public static async Task<EfCoreUpsertResult<TEntity>> UpsertAsync<TEntity>(
        this DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>> matchExpression,
        Func<CancellationToken, ValueTask<TEntity>> createAsync,
        Func<TEntity, CancellationToken, ValueTask> updateAsync,
        Action<UpdateSettersBuilder<TEntity>>? setBasedUpdateExpression = null,
        EfCoreUpsertOptions? options = null,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(dbSet);
        ArgumentNullException.ThrowIfNull(matchExpression);
        ArgumentNullException.ThrowIfNull(createAsync);
        ArgumentNullException.ThrowIfNull(updateAsync);

        var resolvedOptions = options ?? new EfCoreUpsertOptions();
        var dbContext = dbSet.GetService<ICurrentDbContext>().Context;

        if (resolvedOptions.PreferSetBasedUpdate
            && setBasedUpdateExpression is not null
            && dbContext.Database.IsRelational()
            && !HasTrackedMatch(dbSet, matchExpression))
        {
            try
            {
                var affectedRows = await dbSet
                    .Where(matchExpression)
                    .ExecuteUpdateAsync(setBasedUpdateExpression, cancellationToken);

                if (affectedRows > 0)
                {
                    var updatedEntity = resolvedOptions.LoadEntityAfterSetBasedUpdate
                        ? await dbSet.FirstOrDefaultAsync(matchExpression, cancellationToken)
                        : null;

                    return EfCoreUpsertResult<TEntity>.Updated(
                        updatedEntity,
                        EfCoreUpsertExecutionPath.SetBasedUpdate,
                        affectedRows);
                }
            }
            catch (Exception ex) when (
                resolvedOptions.FallbackToTrackedUpdateWhenSetBasedUpdateIsUnsupported
                && ex is InvalidOperationException or NotSupportedException)
            {
                // Some providers or query shapes still cannot translate ExecuteUpdateAsync.
                // Fall back to tracked entity upsert so the caller keeps one reusable API.
            }
        }

        var existingEntity = await dbSet.FirstOrDefaultAsync(matchExpression, cancellationToken);
        if (existingEntity is null)
        {
            var createdEntity = await createAsync(cancellationToken);
            dbSet.Add(createdEntity);
            return EfCoreUpsertResult<TEntity>.Created(createdEntity);
        }

        await updateAsync(existingEntity, cancellationToken);
        return EfCoreUpsertResult<TEntity>.Updated(existingEntity, EfCoreUpsertExecutionPath.TrackedEntity);
    }

    private static bool HasTrackedMatch<TEntity>(
        DbSet<TEntity> dbSet,
        Expression<Func<TEntity, bool>> matchExpression)
        where TEntity : class
    {
        if (dbSet.Local.Count == 0)
            return false;

        var match = matchExpression.Compile();
        return dbSet.Local.Any(match);
    }
}
