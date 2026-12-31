namespace PhotoHub.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string WebRootPath { get; set; } = "wwwroot";

    public string PhotosSubPath { get; set; } = "data/photos";

    public string AvatarsSubPath { get; set; } = "data/avatars";
}
