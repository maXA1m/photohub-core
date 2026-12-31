using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Common.Helpers;

internal static class PaginationHelper
{
    public const int DefaultPageSize = 8;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Normalize(int page, int pageSize, int defaultPageSize = DefaultPageSize)
    {
        var normalizedPage = page < 0 ? 0 : page;
        var normalizedPageSize = pageSize <= 0
            ? defaultPageSize
            : Math.Min(pageSize, MaxPageSize);

        return (normalizedPage, normalizedPageSize);
    }

    public static PagedResult<T> Create<T>(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        var hasMore = ((long)(page + 1) * pageSize) < totalCount;
        return new PagedResult<T>(items, page, pageSize, totalCount, hasMore);
    }

    public static PagedResult<T> Empty<T>(int page, int pageSize, int totalCount = 0) =>
        new([], page, pageSize, totalCount, HasMore: false);
}
