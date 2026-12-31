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

            var manufacturer = CleanExifString(ifd0?.GetDescription(ExifDirectoryBase.TagMake));
            var model = CleanExifString(ifd0?.GetDescription(ExifDirectoryBase.TagModel));

            var iso = ExtractIso(subIfd);
            var exposure = ExtractExposure(subIfd);
            var aperture = ExtractAperture(subIfd);
            var focalLength = ExtractFocalLength(subIfd);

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

    private static string? CleanExifString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = raw.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static int? ExtractIso(ExifSubIfdDirectory? subIfd)
    {
        if (subIfd is null)
        {
            return null;
        }

        int[] isoTags =
        [
            ExifDirectoryBase.TagIsoEquivalent,
            ExifDirectoryBase.TagRecommendedExposureIndex,
            ExifDirectoryBase.TagStandardOutputSensitivity,
        ];

        foreach (var tag in isoTags)
        {
            var parsed = TryReadFirstInt(subIfd, tag);
            if (parsed.HasValue && parsed.Value >= CameraMetadata.MinIso && parsed.Value <= CameraMetadata.MaxIso)
            {
                return parsed.Value;
            }
        }

        return null;
    }

    private static int? TryReadFirstInt(MetadataExtractor.Directory directory, int tagType)
    {
        if (!directory.ContainsTag(tagType))
        {
            return null;
        }

        if (directory.TryGetInt32(tagType, out var direct))
        {
            return direct;
        }

        return directory.GetObject(tagType) switch
        {
            ushort[] ushorts when ushorts.Length > 0 => ushorts[0],
            short[] shorts when shorts.Length > 0 => shorts[0],
            int[] ints when ints.Length > 0 => ints[0],
            uint[] uints when uints.Length > 0 && uints[0] <= int.MaxValue => (int)uints[0],
            _ => null,
        };
    }

    private static double? TryReadDouble(MetadataExtractor.Directory directory, int tagType)
    {
        if (!directory.ContainsTag(tagType))
        {
            return null;
        }

        if (directory.TryGetRational(tagType, out var rational))
        {
            var value = rational.ToDouble();
            if (double.IsFinite(value))
            {
                return value;
            }
        }

        if (directory.TryGetDouble(tagType, out var direct) && double.IsFinite(direct))
        {
            return direct;
        }

        return null;
    }

    private static double? ExtractExposure(ExifSubIfdDirectory? subIfd)
    {
        if (subIfd is null)
        {
            return null;
        }

        var exposure = TryReadDouble(subIfd, ExifDirectoryBase.TagExposureTime);
        if (exposure.HasValue && exposure.Value > 0)
        {
            return Math.Round(exposure.Value, 6);
        }

        var shutterSpeed = TryReadDouble(subIfd, ExifDirectoryBase.TagShutterSpeed);
        if (shutterSpeed.HasValue)
        {
            var computed = Math.Pow(2, -shutterSpeed.Value);
            if (double.IsFinite(computed) && computed > 0)
            {
                return Math.Round(computed, 6);
            }
        }

        return null;
    }

    private static double? ExtractAperture(ExifSubIfdDirectory? subIfd)
    {
        if (subIfd is null)
        {
            return null;
        }

        var aperture = TryReadDouble(subIfd, ExifDirectoryBase.TagFNumber);
        if (aperture.HasValue && aperture.Value > 0 && aperture.Value <= CameraMetadata.MaxAperture)
        {
            return Math.Round(aperture.Value, 2);
        }

        var apex = TryReadDouble(subIfd, ExifDirectoryBase.TagAperture);
        if (apex.HasValue)
        {
            var computed = Math.Pow(2, apex.Value / 2.0);
            if (double.IsFinite(computed) && computed > 0 && computed <= CameraMetadata.MaxAperture)
            {
                return Math.Round(computed, 2);
            }
        }

        return null;
    }

    private static double? ExtractFocalLength(ExifSubIfdDirectory? subIfd)
    {
        if (subIfd is null)
        {
            return null;
        }

        var focalLength = TryReadDouble(subIfd, ExifDirectoryBase.TagFocalLength)
            ?? TryReadDouble(subIfd, ExifDirectoryBase.Tag35MMFilmEquivFocalLength);

        if (focalLength.HasValue && focalLength.Value >= 0)
        {
            return Math.Round(focalLength.Value, 1);
        }

        return null;
    }
}
