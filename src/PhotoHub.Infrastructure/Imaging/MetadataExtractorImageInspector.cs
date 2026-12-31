using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using Microsoft.Extensions.Options;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Infrastructure.Imaging;

public sealed class MetadataExtractorImageInspector : IImageInspector
{
    private const int HeaderSize = 12;

    private readonly ImageUploadOptions _options;

    public MetadataExtractorImageInspector(IOptions<ImageUploadOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    public Task<Result<InspectedImage>> InspectPhotoAsync(
        Stream content,
        string originalFileName,
        long length,
        CancellationToken ct = default)
    {
        return InspectCoreAsync(content, length, _options.MaxPhotoBytes, extractExif: true, ct);
    }

    public Task<Result<InspectedImage>> InspectAvatarAsync(
        Stream content,
        string originalFileName,
        long length,
        CancellationToken ct = default)
    {
        return InspectCoreAsync(content, length, _options.MaxAvatarBytes, extractExif: false, ct);
    }

    private static async Task<Result<InspectedImage>> InspectCoreAsync(
        Stream content,
        long length,
        long maxBytes,
        bool extractExif,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (length <= 0)
        {
            return Result<InspectedImage>.Failure(
                Error.Validation("image.empty", "Image file cannot be empty."));
        }

        if (length > maxBytes)
        {
            var maxMb = Math.Max(1, maxBytes / (1024 * 1024));
            return Result<InspectedImage>.Failure(
                Error.Validation("image.too_large", $"Image exceeds the maximum allowed size of {maxMb} MB."));
        }

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        var header = new byte[HeaderSize];
        var bytesRead = await ReadHeaderAsync(content, header, ct);

        var safeExtension = DetectSafeExtension(header.AsSpan(0, bytesRead));
        if (safeExtension is null)
        {
            return Result<InspectedImage>.Failure(
                Error.Validation(
                    "image.unsupported_format",
                    "Unsupported or invalid image format. Allowed formats are JPEG, PNG, WebP, and GIF."));
        }

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        var exifMetadata = extractExif && content.CanSeek
            ? TryExtractCameraMetadata(content)
            : CameraMetadata.Empty;

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        return Result<InspectedImage>.Success(new InspectedImage(safeExtension, exifMetadata));
    }

    private static async Task<int> ReadHeaderAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), ct);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static string? DetectSafeExtension(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 &&
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF)
        {
            return ".jpg";
        }

        if (header.Length >= 8 &&
            header[0] == 0x89 &&
            header[1] == 0x50 &&
            header[2] == 0x4E &&
            header[3] == 0x47 &&
            header[4] == 0x0D &&
            header[5] == 0x0A &&
            header[6] == 0x1A &&
            header[7] == 0x0A)
        {
            return ".png";
        }

        if (header.Length >= 6 &&
            header[0] == (byte)'G' &&
            header[1] == (byte)'I' &&
            header[2] == (byte)'F' &&
            header[3] == (byte)'8' &&
            (header[4] == (byte)'7' || header[4] == (byte)'9') &&
            header[5] == (byte)'a')
        {
            return ".gif";
        }

        if (header.Length >= 12 &&
            header[0] == (byte)'R' &&
            header[1] == (byte)'I' &&
            header[2] == (byte)'F' &&
            header[3] == (byte)'F' &&
            header[8] == (byte)'W' &&
            header[9] == (byte)'E' &&
            header[10] == (byte)'B' &&
            header[11] == (byte)'P')
        {
            return ".webp";
        }

        return null;
    }

    private static CameraMetadata TryExtractCameraMetadata(Stream stream)
    {
        try
        {
            stream.Position = 0;
            var directories = ImageMetadataReader.ReadMetadata(stream);

            var ifd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
            var subIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();

            var manufacturer = ifd0?.GetDescription(ExifDirectoryBase.TagMake);
            var model = ifd0?.GetDescription(ExifDirectoryBase.TagModel);

            int? iso = null;
            if (subIfd is not null &&
                subIfd.TryGetInt32(ExifDirectoryBase.TagIsoEquivalent, out var parsedIso) &&
                parsedIso >= CameraMetadata.MinIso &&
                parsedIso <= CameraMetadata.MaxIso)
            {
                iso = parsedIso;
            }

            double? exposure = null;
            if (subIfd is not null &&
                subIfd.TryGetDouble(ExifDirectoryBase.TagExposureTime, out var parsedExposure) &&
                double.IsFinite(parsedExposure) &&
                parsedExposure > 0)
            {
                exposure = parsedExposure;
            }

            double? aperture = null;
            if (subIfd is not null &&
                subIfd.TryGetDouble(ExifDirectoryBase.TagFNumber, out var parsedAperture) &&
                double.IsFinite(parsedAperture) &&
                parsedAperture > 0 &&
                parsedAperture <= CameraMetadata.MaxAperture)
            {
                aperture = parsedAperture;
            }

            double? focalLength = null;
            if (subIfd is not null &&
                subIfd.TryGetDouble(ExifDirectoryBase.TagFocalLength, out var parsedFocalLength) &&
                double.IsFinite(parsedFocalLength) &&
                parsedFocalLength >= 0)
            {
                focalLength = parsedFocalLength;
            }

            return CameraMetadata.Create(manufacturer, model, iso, exposure, aperture, focalLength);
        }
        catch (DomainException)
        {
            return CameraMetadata.Empty;
        }
        catch
        {
            return CameraMetadata.Empty;
        }
        finally
        {
            if (stream.CanSeek)
            {
                stream.Position = 0;
            }
        }
    }
}
