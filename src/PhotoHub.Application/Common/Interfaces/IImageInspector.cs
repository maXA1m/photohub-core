using PhotoHub.Application.Common.Models;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Application.Common.Interfaces;

public sealed record InspectedImage(string SafeExtension, CameraMetadata ExifMetadata);

public interface IImageInspector
{
    Task<Result<InspectedImage>> InspectPhotoAsync(
        Stream content,
        string originalFileName,
        long length,
        CancellationToken ct = default);

    Task<Result<InspectedImage>> InspectAvatarAsync(
        Stream content,
        string originalFileName,
        long length,
        CancellationToken ct = default);
}
