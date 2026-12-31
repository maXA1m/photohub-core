using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Users;

public sealed class UserVerification
{
    private UserVerification()
    {
    }

    public int UserId { get; private set; }

    public User User { get; private set; } = null!;

    public int VerifiedByAdminId { get; private set; }

    public User VerifiedByAdmin { get; private set; } = null!;

    public DateTimeOffset VerifiedAtUtc { get; private set; }

    public static UserVerification Create(int userId, int verifiedByAdminId, DateTimeOffset verifiedAtUtc)
    {
        Guard.AgainstNonPositive(userId, "user.invalid_id", "User id must be positive.");
        Guard.AgainstNonPositive(verifiedByAdminId, "user.invalid_admin_id", "Admin user id must be positive.");

        return new UserVerification
        {
            UserId = userId,
            VerifiedByAdminId = verifiedByAdminId,
            VerifiedAtUtc = verifiedAtUtc,
        };
    }
}
