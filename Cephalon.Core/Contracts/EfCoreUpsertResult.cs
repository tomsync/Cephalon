namespace Cephalon.Core.Contracts;

/// <summary>
/// Describes whether an upsert created a new row or updated an existing row.
/// </summary>
public enum EfCoreUpsertOperation
{
    /// <summary>
    /// A new row was staged for insertion.
    /// </summary>
    Created,

    /// <summary>
    /// An existing row was updated.
    /// </summary>
    Updated
}

/// <summary>
/// Describes which execution path the upsert used.
/// </summary>
public enum EfCoreUpsertExecutionPath
{
    /// <summary>
    /// The helper loaded or reused a tracked entity instance and applied updates in memory.
    /// </summary>
    TrackedEntity,

    /// <summary>
    /// The helper executed a relational set-based update directly in the database.
    /// </summary>
    SetBasedUpdate
}

/// <summary>
/// Configures the reusable EF Core upsert helper.
/// </summary>
public sealed class EfCoreUpsertOptions
{
    /// <summary>
    /// Uses a relational <c>ExecuteUpdateAsync</c> fast path when a set-based update expression is provided.
    /// </summary>
    public bool PreferSetBasedUpdate { get; set; } = true;

    /// <summary>
    /// Reloads the updated entity after a set-based update so callers can keep working with the current row state.
    /// </summary>
    public bool LoadEntityAfterSetBasedUpdate { get; set; }

    /// <summary>
    /// Falls back to tracked entity upsert when the provider cannot translate or execute the set-based update.
    /// </summary>
    public bool FallbackToTrackedUpdateWhenSetBasedUpdateIsUnsupported { get; set; } = true;
}

/// <summary>
/// Captures the result of a reusable EF Core upsert operation.
/// </summary>
public sealed record EfCoreUpsertResult<TEntity>(
    EfCoreUpsertOperation Operation,
    EfCoreUpsertExecutionPath ExecutionPath,
    TEntity? Entity,
    int AffectedRows)
    where TEntity : class
{
    /// <summary>
    /// Indicates that the upsert staged a new entity for insertion.
    /// </summary>
    public bool WasCreated => Operation == EfCoreUpsertOperation.Created;

    /// <summary>
    /// Indicates that the upsert updated an existing entity.
    /// </summary>
    public bool WasUpdated => Operation == EfCoreUpsertOperation.Updated;

    /// <summary>
    /// Creates a result for a staged insert.
    /// </summary>
    public static EfCoreUpsertResult<TEntity> Created(TEntity entity)
        => new(EfCoreUpsertOperation.Created, EfCoreUpsertExecutionPath.TrackedEntity, entity, 0);

    /// <summary>
    /// Creates a result for an update.
    /// </summary>
    public static EfCoreUpsertResult<TEntity> Updated(
        TEntity? entity,
        EfCoreUpsertExecutionPath executionPath,
        int affectedRows = 0)
        => new(EfCoreUpsertOperation.Updated, executionPath, entity, affectedRows);
}
