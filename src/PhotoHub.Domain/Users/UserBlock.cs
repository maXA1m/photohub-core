using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Users;

public sealed class UserBlock
{
    private UserBlock()
    {
    }

    public int BlockerId { get; private set; }

    public User Blocker { get; private set; } = null!;

    public int BlockedUserId { get; private set; }

    public User BlockedUser { get; private set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static UserBlock Create(int blockerId, int blockedUserId, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(blockerId, "user.invalid_id", "Blocker id must be positive.");
        Guard.AgainstNonPositive(blockedUserId, "user.invalid_id", "Blocked user id must be positive.");
        Guard.AgainstSameId(blockerId, blockedUserId, "user.cannot_block_self", "A user cannot block themselves.");

        return new UserBlock
        {
            BlockerId = blockerId,
            BlockedUserId = blockedUserId,
            CreatedAtUtc = createdAtUtc,
        };
    }
}
