using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Users;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Common.Helpers;

internal sealed record UserSummaryProjection(
    int Id,
    string UserName,
    string? RealName,
    string? AvatarFileName,
    Gender Gender,
    DateTimeOffset CreatedAtUtc,
    bool IsVerified,
    bool IsPrivate);

internal sealed record RelationshipSnapshot(
    HashSet<int> FollowedUserIds,
    HashSet<int> BlockedUserIds,
    HashSet<int> BlockedByUserIds)
{
    public static RelationshipSnapshot Empty { get; } = new([], [], []);

    public UserSummaryDto ToSummaryDto(UserSummaryProjection user, int? currentUserId)
    {
        var isOtherUser = currentUserId.HasValue && user.Id != currentUserId.Value;

        return new UserSummaryDto(
            Id: user.Id,
            UserName: user.UserName,
            RealName: user.RealName,
            Avatar: user.AvatarFileName,
            AvatarUrl: MediaUrlHelper.GetAvatarUrl(user.UserName, user.AvatarFileName, user.Gender),
            CreatedAtUtc: user.CreatedAtUtc,
            IsVerified: user.IsVerified,
            IsFollowed: isOtherUser && FollowedUserIds.Contains(user.Id),
            IsBlocked: isOtherUser && BlockedUserIds.Contains(user.Id),
            IsBlockedBy: isOtherUser && BlockedByUserIds.Contains(user.Id),
            IsPrivate: user.IsPrivate);
    }
}

internal static class UserRelationshipHelper
{
    public static async Task<RelationshipSnapshot> LoadAsync(
        IApplicationDbContext db,
        int? currentUserId,
        IEnumerable<int> targetUserIds,
        CancellationToken ct)
    {
        if (!currentUserId.HasValue)
        {
            return RelationshipSnapshot.Empty;
        }

        var viewerId = currentUserId.Value;
        var otherIds = targetUserIds
            .Where(id => id != viewerId)
            .Distinct()
            .ToList();

        if (otherIds.Count == 0)
        {
            return RelationshipSnapshot.Empty;
        }

        var followedUserIds = await db.Followings
            .AsNoTracking()
            .Where(f => f.FollowerId == viewerId && otherIds.Contains(f.FollowedUserId))
            .Select(f => f.FollowedUserId)
            .ToHashSetAsync(ct);

        var blocks = await db.UserBlocks
            .AsNoTracking()
            .Where(b =>
                (b.BlockerId == viewerId && otherIds.Contains(b.BlockedUserId)) ||
                (b.BlockedUserId == viewerId && otherIds.Contains(b.BlockerId)))
            .Select(b => new { b.BlockerId, b.BlockedUserId })
            .ToListAsync(ct);

        var blockedUserIds = new HashSet<int>();
        var blockedByUserIds = new HashSet<int>();

        foreach (var block in blocks)
        {
            if (block.BlockerId == viewerId)
            {
                blockedUserIds.Add(block.BlockedUserId);
            }
            else if (block.BlockedUserId == viewerId)
            {
                blockedByUserIds.Add(block.BlockerId);
            }
        }

        return new RelationshipSnapshot(followedUserIds, blockedUserIds, blockedByUserIds);
    }
}
