using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Application.Likes;

public sealed class LikeService : ILikeService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public LikeService(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        TimeProvider timeProvider)
    {
        _db = db;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<Result> LikeAsync(int photoId, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to like a photo."));
        }

        var viewerId = currentUserId.Value;

        var isPhotoVisible = await _db.Photos
            .AsNoTracking()
            .Where(p =>
                p.Id == photoId &&
                !_db.UserBlocks.Any(b => b.BlockerId == p.OwnerId && b.BlockedUserId == viewerId))
            .AnyAsync(ct);

        if (!isPhotoVisible)
        {
            return Result.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        var alreadyLiked = await _db.Likes
            .AsNoTracking()
            .AnyAsync(l => l.PhotoId == photoId && l.UserId == viewerId, ct);

        if (alreadyLiked)
        {
            return Result.Success();
        }

        _db.Likes.Add(Like.Create(photoId, viewerId, _timeProvider.GetUtcNow()));
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result> UnlikeAsync(int photoId, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to unlike a photo."));
        }

        var viewerId = currentUserId.Value;
        var existing = await _db.Likes
            .FirstOrDefaultAsync(l => l.PhotoId == photoId && l.UserId == viewerId, ct);

        if (existing is not null)
        {
            _db.Likes.Remove(existing);
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }
}
