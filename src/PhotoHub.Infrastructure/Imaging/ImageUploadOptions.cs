namespace PhotoHub.Infrastructure.Imaging;

public sealed class ImageUploadOptions
{
    public const string SectionName = "ImageUpload";

    public long MaxPhotoBytes { get; set; } = 10 * 1024 * 1024;

    public long MaxAvatarBytes { get; set; } = 2 * 1024 * 1024;
}
