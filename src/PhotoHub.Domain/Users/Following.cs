using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Users;

public sealed class Following
{
    private Following()
    {
    }

    public int FollowerId { get; private set; }

    public User Follower { get; private set; } = null!;

    public int FollowedUserId { get; private set; }

    public User FollowedUser { get; private set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Following Create(int followerId, int followedUserId, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(followerId, "user.invalid_id", "Follower id must be positive.");
        Guard.AgainstNonPositive(followedUserId, "user.invalid_id", "Followed user id must be positive.");
        Guard.AgainstSameId(followerId, followedUserId, "user.cannot_follow_self", "A user cannot follow themselves.");

        return new Following
        {
            FollowerId = followerId,
            FollowedUserId = followedUserId,
            CreatedAtUtc = createdAtUtc,
        };
    }
}
