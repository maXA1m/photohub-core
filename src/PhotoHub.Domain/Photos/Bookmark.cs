using PhotoHub.Domain.Common;
using PhotoHub.Domain.Users;

namespace PhotoHub.Domain.Photos;

public sealed class Bookmark : Entity
{
    private Bookmark()
    {
    }

    public int UserId { get; private set; }

    public User User { get; private set; } = null!;

    public int PhotoId { get; private set; }

    public Photo Photo { get; private set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Bookmark Create(int userId, int photoId, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(userId, "user.invalid_id", "User id must be positive.");
        Guard.AgainstNonPositive(photoId, "photo.invalid_id", "Photo id must be positive.");

        return new Bookmark
        {
            UserId = userId,
            PhotoId = photoId,
            CreatedAtUtc = createdAtUtc,
        };
    }
}
