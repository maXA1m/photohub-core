using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Helpers;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Users;

public sealed class UserService : IUserService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IFileStorage _fileStorage;
    private readonly IImageInspector _imageInspector;
    private readonly TimeProvider _timeProvider;

    public UserService(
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

    public async Task<UserSummaryDto?> GetCurrentUserAsync(CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return null;
        }

        var user = await ProjectUserSummaries(
                _db.AppUsers.AsNoTracking().Where(u => u.Id == currentUserId.Value))
            .FirstOrDefaultAsync(ct);

        if (user is null)
        {
            return null;
        }

        return RelationshipSnapshot.Empty.ToSummaryDto(user, currentUserId);
    }

    public async Task<ThemePreferenceDto> GetCurrentUserThemeAsync(CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return new ThemePreferenceDto(ThemePreference.Default.Mode, ThemePreference.Default.Accent);
        }

        var theme = await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == currentUserId.Value)
            .Select(u => new ThemePreferenceDto(u.Theme.Mode, u.Theme.Accent))
            .FirstOrDefaultAsync(ct);

        return theme ?? new ThemePreferenceDto(ThemePreference.Default.Mode, ThemePreference.Default.Accent);
    }

    public async Task<PagedResult<UserSummaryDto>> GetAllAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        var query = _db.AppUsers
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAtUtc)
            .ThenBy(u => u.Id);

        return await HydratePagedUsersAsync(query, page, pageSize, currentUserId, ct);
    }

    public async Task<Result<UserProfileDto>> GetProfileAsync(string userName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Result<UserProfileDto>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var normalizedLower = userName.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates parameterless ToLower() to SQL LOWER().
        var target = await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.UserName.ToLower() == normalizedLower)
            .Select(u => new UserProfileProjection(
                u.Id,
                u.UserName,
                u.Profile.RealName,
                u.Profile.AvatarFileName,
                u.Profile.About,
                u.Profile.Gender,
                u.Profile.Website,
                u.CreatedAtUtc,
                u.Verification != null,
                u.IsPrivate,
                u.Theme.Mode,
                u.Theme.Accent))
            .FirstOrDefaultAsync(ct);
#pragma warning restore CA1304, CA1311, CA1862

        if (target is null)
        {
            return Result<UserProfileDto>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);

        var followings = await _db.Followings
            .AsNoTracking()
            .Where(f => f.FollowerId == target.Id)
            .OrderByDescending(f => f.CreatedAtUtc)
            .Select(f => new UserSummaryProjection(
                f.FollowedUser.Id,
                f.FollowedUser.UserName,
                f.FollowedUser.Profile.RealName,
                f.FollowedUser.Profile.AvatarFileName,
                f.FollowedUser.Profile.Gender,
                f.FollowedUser.CreatedAtUtc,
                f.FollowedUser.Verification != null,
                f.FollowedUser.IsPrivate))
            .ToListAsync(ct);

        var followers = await _db.Followings
            .AsNoTracking()
            .Where(f => f.FollowedUserId == target.Id)
            .OrderByDescending(f => f.CreatedAtUtc)
            .Select(f => new UserSummaryProjection(
                f.Follower.Id,
                f.Follower.UserName,
                f.Follower.Profile.RealName,
                f.Follower.Profile.AvatarFileName,
                f.Follower.Profile.Gender,
                f.Follower.CreatedAtUtc,
                f.Follower.Verification != null,
                f.Follower.IsPrivate))
            .ToListAsync(ct);

        var allUserIds = new[] { target.Id }
            .Concat(followings.Select(u => u.Id))
            .Concat(followers.Select(u => u.Id));

        var relationships = await UserRelationshipHelper.LoadAsync(_db, currentUserId, allUserIds, ct);

        var followingDtos = followings
            .Select(u => relationships.ToSummaryDto(u, currentUserId))
            .ToList();

        var followerDtos = followers
            .Select(u => relationships.ToSummaryDto(u, currentUserId))
            .ToList();

        var followerIdSet = followers.Select(u => u.Id).ToHashSet();
        var mutualDtos = followingDtos
            .Where(u => followerIdSet.Contains(u.Id))
            .ToList();

        var isOtherUser = currentUserId.HasValue && target.Id != currentUserId.Value;

        var profileDto = new UserProfileDto(
            Id: target.Id,
            UserName: target.UserName,
            RealName: target.RealName,
            Avatar: target.AvatarFileName,
            AvatarUrl: MediaUrlHelper.GetAvatarUrl(target.UserName, target.AvatarFileName, target.Gender),
            About: target.About,
            Gender: target.Gender,
            Website: target.Website,
            CreatedAtUtc: target.CreatedAtUtc,
            IsVerified: target.IsVerified,
            IsFollowed: isOtherUser && relationships.FollowedUserIds.Contains(target.Id),
            IsBlocked: isOtherUser && relationships.BlockedUserIds.Contains(target.Id),
            IsBlockedBy: isOtherUser && relationships.BlockedByUserIds.Contains(target.Id),
            IsPrivate: target.IsPrivate,
            Theme: new ThemePreferenceDto(target.ThemeMode, target.AccentColor),
            Followings: followingDtos,
            Followers: followerDtos,
            Mutuals: mutualDtos);

        return Result<UserProfileDto>.Success(profileDto);
    }

    public async Task<Result<PagedResult<UserSummaryDto>>> GetBlockedAsync(
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<PagedResult<UserSummaryDto>>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to view blocked users."));
        }

        var (normalizedPage, normalizedPageSize) = PaginationHelper.Normalize(page, pageSize);
        var viewerId = currentUserId.Value;

        var blockedQuery = _db.UserBlocks
            .AsNoTracking()
            .Where(b => b.BlockerId == viewerId)
            .OrderByDescending(b => b.CreatedAtUtc)
            .ThenBy(b => b.BlockedUserId);

        var totalCount = await blockedQuery.CountAsync(ct);
        if (totalCount == 0)
        {
            return Result<PagedResult<UserSummaryDto>>.Success(
                PaginationHelper.Empty<UserSummaryDto>(normalizedPage, normalizedPageSize));
        }

        var projections = await blockedQuery
            .Skip(normalizedPage * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(b => new UserSummaryProjection(
                b.BlockedUser.Id,
                b.BlockedUser.UserName,
                b.BlockedUser.Profile.RealName,
                b.BlockedUser.Profile.AvatarFileName,
                b.BlockedUser.Profile.Gender,
                b.BlockedUser.CreatedAtUtc,
                b.BlockedUser.Verification != null,
                b.BlockedUser.IsPrivate))
            .ToListAsync(ct);

        if (projections.Count == 0)
        {
            return Result<PagedResult<UserSummaryDto>>.Success(
                PaginationHelper.Empty<UserSummaryDto>(normalizedPage, normalizedPageSize, totalCount));
        }

        var relationships = await UserRelationshipHelper.LoadAsync(
            _db,
            currentUserId,
            projections.Select(u => u.Id),
            ct);

        var items = projections
            .Select(u => relationships.ToSummaryDto(u, currentUserId))
            .ToList();

        return Result<PagedResult<UserSummaryDto>>.Success(
            PaginationHelper.Create(items, normalizedPage, normalizedPageSize, totalCount));
    }

    public async Task<PagedResult<UserSummaryDto>> SearchAsync(
        string? query,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        IQueryable<User> usersQuery = _db.AppUsers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates parameterless ToLower() to SQL LOWER().
            usersQuery = usersQuery.Where(u =>
                u.UserName.ToLower().Contains(term) ||
                (u.Profile.RealName != null && u.Profile.RealName.ToLower().Contains(term)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var ordered = usersQuery
            .OrderBy(u => u.UserName)
            .ThenBy(u => u.Id);

        return await HydratePagedUsersAsync(ordered, page, pageSize, currentUserId, ct);
    }

    public async Task<Result> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to update your profile."));
        }

        var user = await _db.AppUsers.FirstOrDefaultAsync(u => u.Id == currentUserId.Value, ct);
        if (user is null)
        {
            return Result.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        try
        {
            user.UpdateProfile(request.RealName, request.About, request.Website, request.Gender);
            user.SetPrivacy(request.IsPrivate);
            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    public async Task<Result<string>> UpdateAvatarAsync(
        Stream fileStream,
        string fileName,
        long fileLength,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<string>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to update your avatar."));
        }

        var user = await _db.AppUsers.FirstOrDefaultAsync(u => u.Id == currentUserId.Value, ct);
        if (user is null)
        {
            return Result<string>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var inspectionResult = await _imageInspector.InspectAvatarAsync(fileStream, fileName, fileLength, ct);
        if (inspectionResult.IsFailure)
        {
            return Result<string>.Failure(inspectionResult.Error!);
        }

        if (fileStream.CanSeek)
        {
            fileStream.Position = 0;
        }

        var saveResult = await _fileStorage.SaveAvatarAsync(
            user.UserName,
            fileStream,
            inspectionResult.Value.SafeExtension,
            ct);

        if (saveResult.IsFailure)
        {
            return Result<string>.Failure(saveResult.Error!);
        }

        var newAvatarFileName = saveResult.Value;
        var previousAvatarFileName = user.Profile.AvatarFileName;

        try
        {
            user.UpdateAvatar(newAvatarFileName);
            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            await TryDeleteAvatarFileAsync(user.UserName, newAvatarFileName);
            return Result<string>.Failure(Error.Validation(ex.Code, ex.Message));
        }
        catch
        {
            await TryDeleteAvatarFileAsync(user.UserName, newAvatarFileName);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousAvatarFileName) &&
            !string.Equals(previousAvatarFileName, newAvatarFileName, StringComparison.Ordinal))
        {
            await TryDeleteAvatarFileAsync(user.UserName, previousAvatarFileName);
        }

        var avatarUrl = MediaUrlHelper.GetAvatarUrl(user.UserName, newAvatarFileName, user.Profile.Gender);
        return Result<string>.Success(avatarUrl);
    }

    public async Task<Result<ThemePreferenceDto>> UpdateThemeAsync(
        UpdateThemeRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result<ThemePreferenceDto>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to update theme preferences."));
        }

        var user = await _db.AppUsers.FirstOrDefaultAsync(u => u.Id == currentUserId.Value, ct);
        if (user is null)
        {
            return Result<ThemePreferenceDto>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        try
        {
            user.UpdateTheme(request.Mode, request.Accent);
            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result<ThemePreferenceDto>.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return Result<ThemePreferenceDto>.Success(new ThemePreferenceDto(user.Theme.Mode, user.Theme.Accent));
    }

    public async Task<Result> FollowAsync(string targetUserName, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to follow a user."));
        }

        var targetUserId = await FindUserIdByNameAsync(targetUserName, ct);
        if (!targetUserId.HasValue)
        {
            return Result.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var viewerId = currentUserId.Value;
        var targetId = targetUserId.Value;

        if (viewerId == targetId)
        {
            return Result.Failure(Error.Validation("user.cannot_follow_self", "A user cannot follow themselves."));
        }

        var blockExists = await _db.UserBlocks
            .AsNoTracking()
            .AnyAsync(
                b => (b.BlockerId == targetId && b.BlockedUserId == viewerId) ||
                     (b.BlockerId == viewerId && b.BlockedUserId == targetId),
                ct);

        if (blockExists)
        {
            return Result.Failure(Error.Forbidden("user.blocked", "Cannot follow this user while a block is active."));
        }

        var alreadyFollowing = await _db.Followings
            .AsNoTracking()
            .AnyAsync(f => f.FollowerId == viewerId && f.FollowedUserId == targetId, ct);

        if (alreadyFollowing)
        {
            return Result.Success();
        }

        try
        {
            _db.Followings.Add(Following.Create(viewerId, targetId, _timeProvider.GetUtcNow()));
            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    public async Task<Result> UnfollowAsync(string targetUserName, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to unfollow a user."));
        }

        var targetUserId = await FindUserIdByNameAsync(targetUserName, ct);
        if (!targetUserId.HasValue)
        {
            return Result.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var viewerId = currentUserId.Value;
        var targetId = targetUserId.Value;

        var existing = await _db.Followings
            .FirstOrDefaultAsync(f => f.FollowerId == viewerId && f.FollowedUserId == targetId, ct);

        if (existing is not null)
        {
            _db.Followings.Remove(existing);
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<Result> BlockAsync(string targetUserName, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to block a user."));
        }

        var targetUserId = await FindUserIdByNameAsync(targetUserName, ct);
        if (!targetUserId.HasValue)
        {
            return Result.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var viewerId = currentUserId.Value;
        var targetId = targetUserId.Value;

        if (viewerId == targetId)
        {
            return Result.Failure(Error.Validation("user.cannot_block_self", "A user cannot block themselves."));
        }

        var alreadyBlocked = await _db.UserBlocks
            .AsNoTracking()
            .AnyAsync(b => b.BlockerId == viewerId && b.BlockedUserId == targetId, ct);

        if (alreadyBlocked)
        {
            return Result.Success();
        }

        try
        {
            _db.UserBlocks.Add(UserBlock.Create(viewerId, targetId, _timeProvider.GetUtcNow()));

            var relatedFollowings = await _db.Followings
                .Where(f =>
                    (f.FollowerId == viewerId && f.FollowedUserId == targetId) ||
                    (f.FollowerId == targetId && f.FollowedUserId == viewerId))
                .ToListAsync(ct);

            if (relatedFollowings.Count > 0)
            {
                _db.Followings.RemoveRange(relatedFollowings);
            }

            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    public async Task<Result> UnblockAsync(string targetUserName, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to unblock a user."));
        }

        var targetUserId = await FindUserIdByNameAsync(targetUserName, ct);
        if (!targetUserId.HasValue)
        {
            return Result.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var viewerId = currentUserId.Value;
        var targetId = targetUserId.Value;

        var existing = await _db.UserBlocks
            .FirstOrDefaultAsync(b => b.BlockerId == viewerId && b.BlockedUserId == targetId, ct);

        if (existing is not null)
        {
            _db.UserBlocks.Remove(existing);
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<Result> ReportAsync(string targetUserName, string reason, CancellationToken ct = default)
    {
        var currentUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!currentUserId.HasValue)
        {
            return Result.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required to report a user."));
        }

        var targetUserId = await FindUserIdByNameAsync(targetUserName, ct);
        if (!targetUserId.HasValue)
        {
            return Result.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        try
        {
            var report = UserReport.Create(
                currentUserId.Value,
                targetUserId.Value,
                reason,
                _timeProvider.GetUtcNow());

            _db.UserReports.Add(report);
            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Validation(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    private async Task<int?> FindUserIdByNameAsync(string userName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        var normalizedLower = userName.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates parameterless ToLower() to SQL LOWER().
        return await _db.AppUsers
            .AsNoTracking()
            .Where(u => u.UserName.ToLower() == normalizedLower)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(ct);
#pragma warning restore CA1304, CA1311, CA1862
    }

    private static IQueryable<UserSummaryProjection> ProjectUserSummaries(IQueryable<User> query)
    {
        return query.Select(u => new UserSummaryProjection(
            u.Id,
            u.UserName,
            u.Profile.RealName,
            u.Profile.AvatarFileName,
            u.Profile.Gender,
            u.CreatedAtUtc,
            u.Verification != null,
            u.IsPrivate));
    }

    private async Task<PagedResult<UserSummaryDto>> HydratePagedUsersAsync(
        IQueryable<User> orderedQuery,
        int page,
        int pageSize,
        int? currentUserId,
        CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = PaginationHelper.Normalize(page, pageSize);

        var totalCount = await orderedQuery.CountAsync(ct);
        if (totalCount == 0)
        {
            return PaginationHelper.Empty<UserSummaryDto>(normalizedPage, normalizedPageSize);
        }

        var projections = await ProjectUserSummaries(
                orderedQuery
                    .Skip(normalizedPage * normalizedPageSize)
                    .Take(normalizedPageSize))
            .ToListAsync(ct);

        if (projections.Count == 0)
        {
            return PaginationHelper.Empty<UserSummaryDto>(normalizedPage, normalizedPageSize, totalCount);
        }

        var relationships = await UserRelationshipHelper.LoadAsync(
            _db,
            currentUserId,
            projections.Select(u => u.Id),
            ct);

        var items = projections
            .Select(u => relationships.ToSummaryDto(u, currentUserId))
            .ToList();

        return PaginationHelper.Create(items, normalizedPage, normalizedPageSize, totalCount);
    }

    private async Task TryDeleteAvatarFileAsync(string userName, string fileName)
    {
        try
        {
            await _fileStorage.DeleteAvatarAsync(userName, fileName, CancellationToken.None);
        }
        catch
        {
            // Best-effort cleanup of avatar file.
        }
    }

    private sealed record UserProfileProjection(
        int Id,
        string UserName,
        string? RealName,
        string? AvatarFileName,
        string? About,
        Gender Gender,
        string? Website,
        DateTimeOffset CreatedAtUtc,
        bool IsVerified,
        bool IsPrivate,
        ThemeMode ThemeMode,
        AccentColor AccentColor);
}
