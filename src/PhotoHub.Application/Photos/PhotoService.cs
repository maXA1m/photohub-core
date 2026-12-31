using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Helpers;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Common.Parsing;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Photos;

public sealed class PhotoService : IPhotoService
{
    private const string DefaultFilterName = "pure";
    private const double ExposureTolerance = 1e-6;
    private const double OpticsTolerance = 1e-4;

    private readonly IApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IFileStorage _fileStorage;
    private readonly IImageInspector _imageInspector;
    private readonly TimeProvider _timeProvider;

    public PhotoService(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        IFileStorage fileStorage,
        IImageInspector imageInspector,
        TimeProvider timeProvider)
    {
        _db = db;
        _currentUser = currentUser;
        _fileStorage = fileStorage;
        _imageInspector = imageInspector;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<PhotoDto>> GetExploreAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);

        var query = ApplyVisibilityFilter(_db.Photos.AsNoTracking(), currentUserId)
            .OrderByDescending(p => p.Likes.Count)
            .ThenByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id);

        return await HydratePagedPhotosAsync(query, page, pageSize, currentUserId, ct);
    }

    public async Task<Result<PagedResult<PhotoDto>>> GetFeedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<PagedResult<PhotoDto>>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to view your feed."));
        }

        var viewerId = currentUserId.Value;

        var query = ApplyVisibilityFilter(
                _db.Photos
                    .AsNoTracking()
                    .Where(p => _db.Followings.Any(f => f.FollowerId == viewerId && f.FollowedUserId == p.OwnerId)),
                currentUserId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id);

        var result = await HydratePagedPhotosAsync(query, page, pageSize, currentUserId, ct);
        return Result<PagedResult<PhotoDto>>.Success(result);
    }

    public async Task<Result<PhotoDto>> GetByIdAsync(int id, bool incrementViews = false, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return Result<PhotoDto>.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);

        var isVisible = await ApplyVisibilityFilter(
                _db.Photos.AsNoTracking().Where(p => p.Id == id),
                currentUserId)
            .AnyAsync(ct);

        if (!isVisible)
        {
            return Result<PhotoDto>.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        if (incrementViews)
        {
            await _db.Photos
                .Where(p => p.Id == id)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(p => p.ViewsCount, p => p.ViewsCount + 1),
                    ct);
        }

        var basePhotos = await ProjectBasePhotos(_db.Photos.AsNoTracking().Where(p => p.Id == id))
            .ToListAsync(ct);

        if (basePhotos.Count == 0)
        {
            return Result<PhotoDto>.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        var hydrated = await HydratePhotosAsync(basePhotos, currentUserId, ct);
        return Result<PhotoDto>.Success(hydrated[0]);
    }

    public async Task<Result<PagedResult<PhotoDto>>> GetByUserAsync(
        string userName,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Result<PagedResult<PhotoDto>>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var normalizedLower = userName.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates parameterless ToLower() to SQL LOWER().
        var targetUserId = await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.UserName.ToLower() == normalizedLower)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(ct);
#pragma warning restore CA1304, CA1311, CA1862

        if (!targetUserId.HasValue)
        {
            return Result<PagedResult<PhotoDto>>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);

        var query = ApplyVisibilityFilter(
                _db.Photos.AsNoTracking().Where(p => p.OwnerId == targetUserId.Value),
                currentUserId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id);

        var result = await HydratePagedPhotosAsync(query, page, pageSize, currentUserId, ct);
        return Result<PagedResult<PhotoDto>>.Success(result);
    }

    public async Task<Result<PagedResult<PhotoDto>>> GetByTagNameAsync(
        string tagName,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            return Result<PagedResult<PhotoDto>>.Failure(Error.NotFound("tag.not_found", "Tag was not found."));
        }

        var normalized = tagName.Trim().ToLowerInvariant();
        var tagId = await _db.Tags
            .AsNoTracking()
            .Where(t => t.Name == normalized)
            .Select(t => (int?)t.Id)
            .FirstOrDefaultAsync(ct);

        if (!tagId.HasValue)
        {
            return Result<PagedResult<PhotoDto>>.Failure(Error.NotFound("tag.not_found", "Tag was not found."));
        }

        var result = await GetByTagIdCoreAsync(tagId.Value, page, pageSize, ct);
        return Result<PagedResult<PhotoDto>>.Success(result);
    }

    public async Task<Result<PagedResult<PhotoDto>>> GetByTagIdAsync(
        int tagId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        if (tagId <= 0)
        {
            return Result<PagedResult<PhotoDto>>.Failure(Error.NotFound("tag.not_found", "Tag was not found."));
        }

        var exists = await _db.Tags.AsNoTracking().AnyAsync(t => t.Id == tagId, ct);
        if (!exists)
        {
            return Result<PagedResult<PhotoDto>>.Failure(Error.NotFound("tag.not_found", "Tag was not found."));
        }

        var result = await GetByTagIdCoreAsync(tagId, page, pageSize, ct);
        return Result<PagedResult<PhotoDto>>.Success(result);
    }

    public async Task<Result<PagedResult<PhotoDto>>> GetBookmarksAsync(
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<PagedResult<PhotoDto>>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to view bookmarks."));
        }

        var viewerId = currentUserId.Value;

        var query = _db.Bookmarks
            .AsNoTracking()
            .Where(b =>
                b.UserId == viewerId &&
                !_db.UserBlocks.Any(ub => ub.BlockerId == b.Photo.OwnerId && ub.BlockedUserId == viewerId))
            .OrderByDescending(b => b.CreatedAtUtc)
            .ThenByDescending(b => b.Id)
            .Select(b => b.Photo);

        var result = await HydratePagedPhotosAsync(query, page, pageSize, currentUserId, ct);
        return Result<PagedResult<PhotoDto>>.Success(result);
    }

    public async Task<PagedResult<PhotoDto>> SearchAsync(PhotoSearchQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        var photosQuery = ApplyVisibilityFilter(_db.Photos.AsNoTracking(), currentUserId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates parameterless ToLower() to SQL LOWER().
            photosQuery = photosQuery.Where(p =>
                (p.Description != null && p.Description.ToLower().Contains(term)) ||
                p.Owner.UserName.ToLower().Contains(term) ||
                (p.Owner.Profile.RealName != null && p.Owner.Profile.RealName.ToLower().Contains(term)) ||
                (p.Camera.Manufacturer != null && p.Camera.Manufacturer.ToLower().Contains(term)) ||
                (p.Camera.Model != null && p.Camera.Model.ToLower().Contains(term)) ||
                p.Filter.Name.Contains(term) ||
                p.PhotoTags.Any(pt => pt.Tag.Name.Contains(term)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        if (query.Iso.HasValue)
        {
            var iso = query.Iso.Value;
            photosQuery = photosQuery.Where(p => p.Camera.Iso == iso);
        }

        if (query.Exposure.HasValue)
        {
            var min = query.Exposure.Value - ExposureTolerance;
            var max = query.Exposure.Value + ExposureTolerance;
            photosQuery = photosQuery.Where(p =>
                p.Camera.Exposure.HasValue &&
                p.Camera.Exposure.Value >= min &&
                p.Camera.Exposure.Value <= max);
        }

        if (query.Aperture.HasValue)
        {
            var min = query.Aperture.Value - OpticsTolerance;
            var max = query.Aperture.Value + OpticsTolerance;
            photosQuery = photosQuery.Where(p =>
                p.Camera.Aperture.HasValue &&
                p.Camera.Aperture.Value >= min &&
                p.Camera.Aperture.Value <= max);
        }

        if (query.FocalLength.HasValue)
        {
            var min = query.FocalLength.Value - OpticsTolerance;
            var max = query.FocalLength.Value + OpticsTolerance;
            photosQuery = photosQuery.Where(p =>
                p.Camera.FocalLength.HasValue &&
                p.Camera.FocalLength.Value >= min &&
                p.Camera.FocalLength.Value <= max);
        }

        var ordered = photosQuery
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id);

        return await HydratePagedPhotosAsync(ordered, query.Page, query.PageSize, currentUserId, ct);
    }

    public async Task<IReadOnlyList<FilterDto>> GetFiltersAsync(CancellationToken ct = default)
    {
        return await _db.Filters
            .AsNoTracking()
            .OrderBy(f => f.Id)
            .Select(f => new FilterDto(f.Id, f.Name))
            .ToListAsync(ct);
    }

    public async Task<Result<PhotoDto>> CreateAsync(
        CreatePhotoRequest request,
        Stream fileStream,
        string fileName,
        long fileLength,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(fileStream);

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<PhotoDto>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to upload a photo."));
        }

        var ownerUserName = await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == currentUserId.Value)
            .Select(u => u.UserName)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(ownerUserName))
        {
            return Result<PhotoDto>.Failure(Error.Unauthorized("auth.unauthorized", "User account was not found."));
        }

        var filterResult = await ResolveFilterIdAsync(request.Filter, ct);
        if (filterResult.IsFailure)
        {
            return Result<PhotoDto>.Failure(filterResult.Error!);
        }

        var tagNames = TagParser.Parse(request.Tags);
        var tagValidationError = ValidateTagNames(tagNames);
        if (tagValidationError is not null)
        {
            return Result<PhotoDto>.Failure(tagValidationError);
        }

        var inspectionResult = await _imageInspector.InspectPhotoAsync(fileStream, fileName, fileLength, ct);
        if (inspectionResult.IsFailure)
        {
            return Result<PhotoDto>.Failure(inspectionResult.Error!);
        }

        CameraMetadata camera;
        try
        {
            camera = CameraMetadata.Create(
                    request.Manufacturer,
                    request.Model,
                    request.Iso,
                    request.Exposure,
                    request.Aperture,
                    request.FocalLength)
                .MergeMissing(inspectionResult.Value.ExifMetadata);
        }
        catch (DomainException ex)
        {
            return Result<PhotoDto>.Failure(Error.Validation(ex.Code, ex.Message));
        }

        if (fileStream.CanSeek)
        {
            fileStream.Position = 0;
        }

        var saveFileResult = await _fileStorage.SavePhotoAsync(
            ownerUserName,
            fileStream,
            inspectionResult.Value.SafeExtension,
            ct);

        if (saveFileResult.IsFailure)
        {
            return Result<PhotoDto>.Failure(saveFileResult.Error!);
        }

        var savedFileName = saveFileResult.Value;

        try
        {
            var photo = Photo.Create(
                currentUserId.Value,
                filterResult.Value,
                savedFileName,
                request.Description,
                camera,
                _timeProvider.GetUtcNow());

            _db.Photos.Add(photo);
            await _db.SaveChangesAsync(ct);

            if (tagNames.Count > 0)
            {
                var tagIds = await ResolveTagIdsAsync(tagNames, ct);
                photo.ReplaceTags(tagIds);
                await _db.SaveChangesAsync(ct);
            }

            return await GetByIdAsync(photo.Id, incrementViews: false, ct);
        }
        catch (DomainException ex)
        {
            await TryDeletePhotoFileAsync(ownerUserName, savedFileName);
            return Result<PhotoDto>.Failure(Error.Validation(ex.Code, ex.Message));
        }
        catch
        {
            await TryDeletePhotoFileAsync(ownerUserName, savedFileName);
            throw;
        }
    }

    public async Task<Result<PhotoDto>> UpdateAsync(
        int photoId,
        UpdatePhotoRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<PhotoDto>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to edit a photo."));
        }

        var photo = await _db.Photos
            .Include(p => p.PhotoTags)
            .FirstOrDefaultAsync(p => p.Id == photoId, ct);

        if (photo is null)
        {
            return Result<PhotoDto>.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        if (!photo.CanEditOrDelete(currentUserId.Value, _currentUser.IsAdmin))
        {
            return Result<PhotoDto>.Failure(
                Error.Forbidden("photo.forbidden", "You do not have permission to edit this photo."));
        }

        var filterResult = await ResolveFilterIdAsync(request.Filter, ct);
        if (filterResult.IsFailure)
        {
            return Result<PhotoDto>.Failure(filterResult.Error!);
        }

        var tagNames = TagParser.Parse(request.Tags);
        var tagValidationError = ValidateTagNames(tagNames);
        if (tagValidationError is not null)
        {
            return Result<PhotoDto>.Failure(tagValidationError);
        }

        try
        {
            var camera = CameraMetadata.Create(
                request.Manufacturer,
                request.Model,
                request.Iso,
                request.Exposure,
                request.Aperture,
                request.FocalLength);

            photo.UpdateDetails(filterResult.Value, request.Description, camera);

            var tagIds = await ResolveTagIdsAsync(tagNames, ct);
            photo.ReplaceTags(tagIds);

            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result<PhotoDto>.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return await GetByIdAsync(photo.Id, incrementViews: false, ct);
    }

    public async Task<Result> DeleteAsync(int photoId, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to delete a photo."));
        }

        var photo = await _db.Photos
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == photoId, ct);

        if (photo is null)
        {
            return Result.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        if (!photo.CanEditOrDelete(currentUserId.Value, _currentUser.IsAdmin))
        {
            return Result.Failure(
                Error.Forbidden("photo.forbidden", "You do not have permission to delete this photo."));
        }

        var ownerUserName = photo.Owner.UserName;
        var fileName = photo.FileName;

        _db.Photos.Remove(photo);
        await _db.SaveChangesAsync(ct);

        await _fileStorage.DeletePhotoAsync(ownerUserName, fileName, ct);

        return Result.Success();
    }

    public async Task<Result> BookmarkAsync(int photoId, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to bookmark a photo."));
        }

        var isVisible = await ApplyVisibilityFilter(
                _db.Photos.AsNoTracking().Where(p => p.Id == photoId),
                currentUserId)
            .AnyAsync(ct);

        if (!isVisible)
        {
            return Result.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        var viewerId = currentUserId.Value;
        var exists = await _db.Bookmarks
            .AsNoTracking()
            .AnyAsync(b => b.UserId == viewerId && b.PhotoId == photoId, ct);

        if (exists)
        {
            return Result.Success();
        }

        _db.Bookmarks.Add(Bookmark.Create(viewerId, photoId, _timeProvider.GetUtcNow()));
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result> RemoveBookmarkAsync(int photoId, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to remove a bookmark."));
        }

        var viewerId = currentUserId.Value;
        var bookmark = await _db.Bookmarks
            .FirstOrDefaultAsync(b => b.UserId == viewerId && b.PhotoId == photoId, ct);

        if (bookmark is not null)
        {
            _db.Bookmarks.Remove(bookmark);
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<Result> ReportAsync(int photoId, string reason, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to report a photo."));
        }

        var isVisible = await ApplyVisibilityFilter(
                _db.Photos.AsNoTracking().Where(p => p.Id == photoId),
                currentUserId)
            .AnyAsync(ct);

        if (!isVisible)
        {
            return Result.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        try
        {
            var report = PhotoReport.Create(currentUserId.Value, photoId, reason, _timeProvider.GetUtcNow());
            _db.PhotoReports.Add(report);
            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    private async Task<PagedResult<PhotoDto>> GetByTagIdCoreAsync(
        int tagId,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);

        var query = ApplyVisibilityFilter(
                _db.Photos.AsNoTracking().Where(p => p.PhotoTags.Any(pt => pt.TagId == tagId)),
                currentUserId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id);

        return await HydratePagedPhotosAsync(query, page, pageSize, currentUserId, ct);
    }

    private IQueryable<Photo> ApplyVisibilityFilter(IQueryable<Photo> query, int? currentUserId)
    {
        if (!currentUserId.HasValue)
        {
            return query;
        }

        var viewerId = currentUserId.Value;
        return query.Where(p => !_db.UserBlocks.Any(b => b.BlockerId == p.OwnerId && b.BlockedUserId == viewerId));
    }

    private async Task<PagedResult<PhotoDto>> HydratePagedPhotosAsync(
        IQueryable<Photo> orderedQuery,
        int page,
        int pageSize,
        int? currentUserId,
        CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = PaginationHelper.Normalize(page, pageSize);

        var totalCount = await orderedQuery.CountAsync(ct);
        if (totalCount == 0)
        {
            return PaginationHelper.Empty<PhotoDto>(normalizedPage, normalizedPageSize);
        }

        var basePhotos = await ProjectBasePhotos(
                orderedQuery
                    .Skip(normalizedPage * normalizedPageSize)
                    .Take(normalizedPageSize))
            .ToListAsync(ct);

        if (basePhotos.Count == 0)
        {
            return PaginationHelper.Empty<PhotoDto>(normalizedPage, normalizedPageSize, totalCount);
        }

        var items = await HydratePhotosAsync(basePhotos, currentUserId, ct);
        return PaginationHelper.Create(items, normalizedPage, normalizedPageSize, totalCount);
    }

    private static IQueryable<PhotoBaseProjection> ProjectBasePhotos(IQueryable<Photo> query)
    {
        return query.Select(p => new PhotoBaseProjection(
            p.Id,
            p.FileName,
            p.Filter.Name,
            p.Description,
            p.ViewsCount,
            p.CreatedAtUtc,
            p.Camera.Manufacturer,
            p.Camera.Model,
            p.Camera.Iso,
            p.Camera.Exposure,
            p.Camera.Aperture,
            p.Camera.FocalLength,
            new UserSummaryProjection(
                p.Owner.Id,
                p.Owner.UserName,
                p.Owner.Profile.RealName,
                p.Owner.Profile.AvatarFileName,
                p.Owner.Profile.Gender,
                p.Owner.CreatedAtUtc,
                p.Owner.Verification != null,
                p.Owner.IsPrivate)));
    }

    private async Task<IReadOnlyList<PhotoDto>> HydratePhotosAsync(
        IReadOnlyList<PhotoBaseProjection> basePhotos,
        int? currentUserId,
        CancellationToken ct)
    {
        if (basePhotos.Count == 0)
        {
            return [];
        }

        var photoIds = basePhotos.Select(p => p.Id).ToList();

        var likes = await _db.Likes
            .AsNoTracking()
            .Where(l => photoIds.Contains(l.PhotoId))
            .OrderByDescending(l => l.CreatedAtUtc)
            .ThenByDescending(l => l.Id)
            .Select(l => new LikeProjection(
                l.Id,
                l.PhotoId,
                l.CreatedAtUtc,
                new UserSummaryProjection(
                    l.User.Id,
                    l.User.UserName,
                    l.User.Profile.RealName,
                    l.User.Profile.AvatarFileName,
                    l.User.Profile.Gender,
                    l.User.CreatedAtUtc,
                    l.User.Verification != null,
                    l.User.IsPrivate)))
            .ToListAsync(ct);

        var comments = await _db.Comments
            .AsNoTracking()
            .Where(c => photoIds.Contains(c.PhotoId))
            .OrderBy(c => c.CreatedAtUtc)
            .ThenBy(c => c.Id)
            .Select(c => new CommentProjection(
                c.Id,
                c.PhotoId,
                c.Text,
                c.CreatedAtUtc,
                new UserSummaryProjection(
                    c.Author.Id,
                    c.Author.UserName,
                    c.Author.Profile.RealName,
                    c.Author.Profile.AvatarFileName,
                    c.Author.Profile.Gender,
                    c.Author.CreatedAtUtc,
                    c.Author.Verification != null,
                    c.Author.IsPrivate)))
            .ToListAsync(ct);

        var tags = await _db.PhotoTags
            .AsNoTracking()
            .Where(pt => photoIds.Contains(pt.PhotoId))
            .OrderBy(pt => pt.Tag.Name)
            .Select(pt => new PhotoTagProjection(pt.PhotoId, pt.Tag.Id, pt.Tag.Name))
            .ToListAsync(ct);

        HashSet<int> bookmarkedPhotoIds = [];
        if (currentUserId.HasValue)
        {
            var viewerId = currentUserId.Value;
            bookmarkedPhotoIds = await _db.Bookmarks
                .AsNoTracking()
                .Where(b => b.UserId == viewerId && photoIds.Contains(b.PhotoId))
                .Select(b => b.PhotoId)
                .ToHashSetAsync(ct);
        }

        var allUserIds = basePhotos.Select(p => p.Owner.Id)
            .Concat(likes.Select(l => l.Owner.Id))
            .Concat(comments.Select(c => c.Author.Id));

        var relationships = await UserRelationshipHelper.LoadAsync(_db, currentUserId, allUserIds, ct);

        var likesByPhoto = likes.ToLookup(l => l.PhotoId);
        var commentsByPhoto = comments.ToLookup(c => c.PhotoId);
        var tagsByPhoto = tags.ToLookup(t => t.PhotoId);

        var results = new List<PhotoDto>(basePhotos.Count);

        foreach (var photo in basePhotos)
        {
            var photoLikes = likesByPhoto[photo.Id]
                .Select(l => new LikeDto(
                    l.Id,
                    l.CreatedAtUtc,
                    relationships.ToSummaryDto(l.Owner, currentUserId)))
                .ToList();

            var photoComments = commentsByPhoto[photo.Id]
                .Select(c => new CommentDto(
                    c.Id,
                    c.Text,
                    c.CreatedAtUtc,
                    relationships.ToSummaryDto(c.Author, currentUserId)))
                .ToList();

            var photoTags = tagsByPhoto[photo.Id]
                .Select(t => new TagDto(t.TagId, t.TagName))
                .ToList();

            var liked = currentUserId.HasValue && likesByPhoto[photo.Id].Any(l => l.Owner.Id == currentUserId.Value);
            var bookmarked = currentUserId.HasValue && bookmarkedPhotoIds.Contains(photo.Id);

            results.Add(new PhotoDto(
                Id: photo.Id,
                Path: photo.FileName,
                ImageUrl: MediaUrlHelper.GetPhotoUrl(photo.Owner.UserName, photo.FileName),
                Filter: photo.FilterName,
                Description: photo.Description,
                CountViews: photo.ViewsCount,
                CreatedAtUtc: photo.CreatedAtUtc,
                Owner: relationships.ToSummaryDto(photo.Owner, currentUserId),
                Liked: liked,
                Bookmarked: bookmarked,
                Camera: new CameraMetadataDto(
                    photo.Manufacturer,
                    photo.Model,
                    photo.Iso,
                    photo.Exposure,
                    photo.Aperture,
                    photo.FocalLength),
                Likes: photoLikes,
                Comments: photoComments,
                Tags: photoTags));
        }

        return results;
    }

    private async Task<Result<int>> ResolveFilterIdAsync(string? filterName, CancellationToken ct)
    {
        var normalized = string.IsNullOrWhiteSpace(filterName)
            ? DefaultFilterName
            : filterName.Trim().ToLowerInvariant();

        var filterId = await _db.Filters
            .AsNoTracking()
            .Where(f => f.Name == normalized)
            .Select(f => (int?)f.Id)
            .FirstOrDefaultAsync(ct);

        if (!filterId.HasValue)
        {
            return Result<int>.Failure(
                Error.Validation("photo.invalid_filter", $"Filter '{normalized}' does not exist."));
        }

        return Result<int>.Success(filterId.Value);
    }

    private static Error? ValidateTagNames(IReadOnlyList<string> tagNames)
    {
        foreach (var tagName in tagNames)
        {
            try
            {
                _ = Tag.Create(tagName);
            }
            catch (DomainException ex)
            {
                return Error.Validation(ex.Code, ex.Message);
            }
        }

        return null;
    }

    private async Task<IReadOnlyList<int>> ResolveTagIdsAsync(IReadOnlyList<string> tagNames, CancellationToken ct)
    {
        if (tagNames.Count == 0)
        {
            return [];
        }

        var existingTags = await _db.Tags
            .Where(t => tagNames.Contains(t.Name))
            .ToListAsync(ct);

        var existingNames = existingTags
            .Select(t => t.Name)
            .ToHashSet(StringComparer.Ordinal);

        var createdAny = false;
        foreach (var name in tagNames)
        {
            if (existingNames.Add(name))
            {
                var newTag = Tag.Create(name);
                _db.Tags.Add(newTag);
                existingTags.Add(newTag);
                createdAny = true;
            }
        }

        if (createdAny)
        {
            await _db.SaveChangesAsync(ct);
        }

        return existingTags.Select(t => t.Id).ToList();
    }

    private async Task TryDeletePhotoFileAsync(string ownerUserName, string fileName)
    {
        try
        {
            await _fileStorage.DeletePhotoAsync(ownerUserName, fileName, CancellationToken.None);
        }
        catch
        {
            // Best-effort cleanup of orphaned file.
        }
    }

    private sealed record PhotoBaseProjection(
        int Id,
        string FileName,
        string FilterName,
        string? Description,
        int ViewsCount,
        DateTimeOffset CreatedAtUtc,
        string? Manufacturer,
        string? Model,
        int? Iso,
        double? Exposure,
        double? Aperture,
        double? FocalLength,
        UserSummaryProjection Owner);

    private sealed record LikeProjection(
        int Id,
        int PhotoId,
        DateTimeOffset CreatedAtUtc,
        UserSummaryProjection Owner);

    private sealed record CommentProjection(
        int Id,
        int PhotoId,
        string Text,
        DateTimeOffset CreatedAtUtc,
        UserSummaryProjection Author);

    private sealed record PhotoTagProjection(
        int PhotoId,
        int TagId,
        string TagName);
}
