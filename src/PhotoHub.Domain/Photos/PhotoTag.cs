using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Photos;

public sealed class PhotoTag
{
    private PhotoTag()
    {
    }

    internal PhotoTag(Photo photo, int tagId)
    {
        Guard.AgainstNonPositive(tagId, "tag.invalid_id", "Tag id must be positive.");

        Photo = photo;
        PhotoId = photo.Id;
        TagId = tagId;
    }

    public int PhotoId { get; private set; }

    public Photo Photo { get; private set; } = null!;

    public int TagId { get; private set; }

    public Tag Tag { get; private set; } = null!;

    public static PhotoTag Create(int photoId, int tagId)
    {
        Guard.AgainstNonPositive(photoId, "photo.invalid_id", "Photo id must be positive.");
        Guard.AgainstNonPositive(tagId, "tag.invalid_id", "Tag id must be positive.");

        return new PhotoTag
        {
            PhotoId = photoId,
            TagId = tagId,
        };
    }
}
