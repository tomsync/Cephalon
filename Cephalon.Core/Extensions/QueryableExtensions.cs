using Cephalon.Extensions.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Cephalon.Core.Extensions;

/// <summary>
/// Provides paging, filtering, searching, and sorting helpers for queryable sources.
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Applies sieve filtering, searching, and sorting to a query.
    /// </summary>
    public static IQueryable<T> ApplySieve<T>(this IQueryable<T> query, SieveModel? sieve)
    {
        if (sieve is null)
            return query;

        sieve.Normalize();

        query = query.ApplyFilters(sieve.filters);
        query = query.ApplySearch(sieve.search);
        query = query.ApplySorting(sieve.sorts);
        return query;
    }

    /// <summary>
    /// Converts a query to a paginated result after applying sieve operations.
    /// </summary>
    public static PaginatedResult<T> ToPaged<T>(this IQueryable<T> query, SieveModel? sieve)
    {
        var normalized = (sieve ?? new SieveModel()).Normalize();
        var filteredQuery = query.ApplySieve(normalized);
        var totalItems = filteredQuery.Count();
        var items = filteredQuery
            .Skip((normalized.page - 1) * normalized.page_size)
            .Take(normalized.page_size)
            .ToArray();

        return new PaginatedResult<T>(items, totalItems, normalized.page, normalized.page_size);
    }

    /// <summary>
    /// Converts a query to a paginated result asynchronously after applying sieve operations.
    /// </summary>
    public static async Task<PaginatedResult<T>> ToPagedAsync<T>(
        this IQueryable<T> query,
        SieveModel? sieve,
        CancellationToken cancellationToken = default)
    {
        var normalized = (sieve ?? new SieveModel()).Normalize();
        var filteredQuery = query.ApplySieve(normalized);
        int totalItems;
        T[] items;

        if (filteredQuery.Provider is IAsyncQueryProvider)
        {
            totalItems = await filteredQuery.CountAsync(cancellationToken);
            items = await filteredQuery
                .Skip((normalized.page - 1) * normalized.page_size)
                .Take(normalized.page_size)
                .ToArrayAsync(cancellationToken);
        }
        else
        {
            totalItems = filteredQuery.Count();
            items = filteredQuery
                .Skip((normalized.page - 1) * normalized.page_size)
                .Take(normalized.page_size)
                .ToArray();
        }

        return new PaginatedResult<T>(items, totalItems, normalized.page, normalized.page_size);
    }

    /// <summary>
    /// Applies a filter expression to a query.
    /// </summary>
    public static IQueryable<T> ApplyFilters<T>(this IQueryable<T> query, string? filters)
        => SieveDynamicLinqHelper.ApplyFilters(query, filters);

    /// <summary>
    /// Applies a sort expression to a query.
    /// </summary>
    public static IQueryable<T> ApplySorting<T>(this IQueryable<T> query, string? sorts)
        => SieveDynamicLinqHelper.ApplySorting(query, sorts);

    /// <summary>
    /// Applies a free-text search to a query.
    /// </summary>
    public static IQueryable<T> ApplySearch<T>(this IQueryable<T> query, string? search)
        => SieveDynamicLinqHelper.ApplySearch(query, search);
}
