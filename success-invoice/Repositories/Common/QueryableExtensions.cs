using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SuccessInvoice.DTOs.Common;

namespace SuccessInvoice.Repositories.Common;

public static class QueryableExtensions
{
    public static IQueryable<T> ApplySorting<T>(
        this IQueryable<T> query,
        string? sortBy,
        string? sortDirection,
        IReadOnlyDictionary<string, Expression<Func<T, object>>> allowedColumns,
        string defaultSortColumn)
    {
        var isAsc = string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);

        Expression<Func<T, object>>? keySelector = null;
        if (!string.IsNullOrWhiteSpace(sortBy) && allowedColumns.TryGetValue(sortBy.Trim(), out var matched))
        {
            keySelector = matched;
        }
        else if (allowedColumns.TryGetValue(defaultSortColumn, out var fallback))
        {
            keySelector = fallback;
        }

        if (keySelector is null) return query;

        return isAsc ? query.OrderBy(keySelector) : query.OrderByDescending(keySelector);
    }

    public static async Task<PagedResult<TResult>> ToPagedResultAsync<TEntity, TResult>(
        this IQueryable<TEntity> query,
        PagedQueryRequest request,
        Func<TEntity, TResult> mapper,
        string resolvedSortBy,
        CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var totalCount = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TResult>
        {
            Items = entities.Select(mapper).ToList(),
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = totalCount,
            SortBy = resolvedSortBy,
            SortDirection = request.SortDirection ?? "desc"
        };
    }

    public static string ResolveSortColumn<T>(
        string? sortBy,
        IReadOnlyDictionary<string, Expression<Func<T, object>>> allowedColumns,
        string defaultSortColumn)
    {
        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            foreach (var key in allowedColumns.Keys)
            {
                if (string.Equals(key, sortBy.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return key;
                }
            }
        }

        return defaultSortColumn;
    }
}

