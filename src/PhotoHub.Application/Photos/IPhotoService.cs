using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Photos;

public interface IPhotoService
{
    Task<PagedResult<PhotoDto>> GetExploreAsync(int page, int pageSize, CancellationToken ct = default);

    Task<Result<PagedResult<PhotoDto>>> GetFeedAsync(int page, int pageSize, CancellationToken ct = default);

    Task<Result<PhotoDto>> GetByIdAsync(int id, bool incrementViews = false, CancellationToken ct = default);

    Task<Result<PagedResult<PhotoDto>>> GetByUserAsync(string userName, int page, int pageSize, CancellationToken ct = default);

    Task<Result<PagedResult<PhotoDto>>> GetByTagNameAsync(string tagName, int page, int pageSize, CancellationToken ct = default);

    Task<Result<PagedResult<PhotoDto>>> GetByTagIdAsync(int tagId, int page, int pageSize, CancellationToken ct = default);

    Task<Result<PagedResult<PhotoDto>>> GetBookmarksAsync(int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<PhotoDto>> SearchAsync(PhotoSearchQuery query, CancellationToken ct = default);

    Task<IReadOnlyList<FilterDto>> GetFiltersAsync(CancellationToken ct = default);

    Task<Result<PhotoDto>> CreateAsync(
        CreatePhotoRequest request,
        Stream fileStream,
        string fileName,
        long fileLength,
        CancellationToken ct = default);

    Task<Result<PhotoDto>> UpdateAsync(int photoId, UpdatePhotoRequest request, CancellationToken ct = default);

    Task<Result> DeleteAsync(int photoId, CancellationToken ct = default);

    Task<Result> BookmarkAsync(int photoId, CancellationToken ct = default);

    Task<Result> RemoveBookmarkAsync(int photoId, CancellationToken ct = default);

    Task<Result> ReportAsync(int photoId, string reason, CancellationToken ct = default);
}
