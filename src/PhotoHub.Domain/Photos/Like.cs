using PhotoHub.Domain.Common;
using PhotoHub.Domain.Users;

namespace PhotoHub.Domain.Photos;

public sealed class Like : Entity
{
    private Like()
    {
    }

    internal Like(Photo photo, int userId, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(userId, "user.invalid_id", "User id must be positive.");

        Photo = photo;
        PhotoId = photo.Id;
        UserId = userId;
        CreatedAtUtc = createdAtUtc;
    }

    public int PhotoId { get; private set; }

    public Photo Photo { get; private set; } = null!;

    public int UserId { get; private set; }

    public User User { get; private set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Like Create(int photoId, int userId, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(photoId, "photo.invalid_id", "Photo id must be positive.");
        Guard.AgainstNonPositive(userId, "user.invalid_id", "User id must be positive.");

        return new Like
        {
            PhotoId = photoId,
            UserId = userId,
            CreatedAtUtc = createdAtUtc,
        };
    }
}
