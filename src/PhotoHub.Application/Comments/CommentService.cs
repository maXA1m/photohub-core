using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Helpers;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;
using PhotoHub.Application.Users;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Application.Comments;

public sealed class CommentService : ICommentService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public CommentService(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        TimeProvider timeProvider)
    {
        _db = db;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<Result<CommentDto>> AddAsync(int photoId, string text, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<CommentDto>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to add a comment."));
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
            return Result<CommentDto>.Failure(Error.NotFound("photo.not_found", "Photo was not found."));
        }

        Comment comment;
        try
        {
            comment = Comment.Create(photoId, viewerId, text, _timeProvider.GetUtcNow());
        }
        catch (DomainException ex)
        {
            return Result<CommentDto>.Failure(Error.Validation(ex.Code, ex.Message));
        }

        _db.Comments.Add(comment);
        await _db.SaveChangesAsync(ct);

        var author = await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == viewerId)
            .Select(u => new UserSummaryProjection(
                u.Id,
                u.UserName,
                u.Profile.RealName,
                u.Profile.AvatarFileName,
                u.Profile.Gender,
                u.CreatedAtUtc,
                u.Verification != null,
                u.IsPrivate))
            .FirstOrDefaultAsync(ct);

        if (author is null)
        {
            return Result<CommentDto>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var ownerDto = new UserSummaryDto(
            Id: author.Id,
            UserName: author.UserName,
            RealName: author.RealName,
            Avatar: author.AvatarFileName,
            AvatarUrl: MediaUrlHelper.GetAvatarUrl(author.UserName, author.AvatarFileName, author.Gender),
            CreatedAtUtc: author.CreatedAtUtc,
            IsVerified: author.IsVerified,
            IsFollowed: false,
            IsBlocked: false,
            IsBlockedBy: false,
            IsPrivate: author.IsPrivate);

        return Result<CommentDto>.Success(new CommentDto(
            comment.Id,
            comment.Text,
            comment.CreatedAtUtc,
            ownerDto));
    }

    public async Task<Result> DeleteAsync(int commentId, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to delete a comment."));
        }

        var comment = await _db.Comments
            .Include(c => c.Photo)
            .FirstOrDefaultAsync(c => c.Id == commentId, ct);

        if (comment is null)
        {
            return Result.Failure(Error.NotFound("comment.not_found", "Comment was not found."));
        }

        if (!comment.Photo.CanDeleteComment(comment, currentUserId.Value, _currentUser.IsAdmin))
        {
            return Result.Failure(
                Error.Forbidden("comment.forbidden", "You do not have permission to delete this comment."));
        }

        _db.Comments.Remove(comment);
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }
}
