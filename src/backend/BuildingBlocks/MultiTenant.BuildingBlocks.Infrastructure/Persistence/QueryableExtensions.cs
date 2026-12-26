using Microsoft.EntityFrameworkCore;
using MultiTenant.BuildingBlocks.Application;

namespace MultiTenant.BuildingBlocks.Infrastructure.Persistence;

public static class QueryableExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        PagedQuery pagedQuery,
        CancellationToken cancellationToken = default)
    {
        var page = pagedQuery.NormalizedPage;
        var pageSize = pagedQuery.NormalizedPageSize;
        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, pageSize, totalCount);
    }
}
