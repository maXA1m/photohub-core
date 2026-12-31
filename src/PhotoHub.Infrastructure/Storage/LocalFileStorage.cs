using Microsoft.Extensions.Options;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;

namespace PhotoHub.Infrastructure.Storage;

public sealed class LocalFileStorage : IFileStorage
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".png",
        ".webp",
        ".gif",
    };

    private readonly StorageOptions _options;

    public LocalFileStorage(IOptions<StorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    public Task<Result<string>> SavePhotoAsync(
        string ownerUserName,
        Stream content,
        string safeExtension,
        CancellationToken ct = default)
    {
        return SaveFileCoreAsync(
            _options.PhotosSubPath,
            ownerUserName,
            content,
            safeExtension,
            filePrefix: string.Empty,
            ct);
    }

    public Task<Result<string>> SaveAvatarAsync(
        string ownerUserName,
        Stream content,
        string safeExtension,
        CancellationToken ct = default)
    {
        return SaveFileCoreAsync(
            _options.AvatarsSubPath,
            ownerUserName,
            content,
            safeExtension,
            filePrefix: "avatar-",
            ct);
    }

    public Task DeletePhotoAsync(string ownerUserName, string fileName, CancellationToken ct = default)
    {
        DeleteFileCore(_options.PhotosSubPath, ownerUserName, fileName, ct);
        return Task.CompletedTask;
    }

    public Task DeleteAvatarAsync(string ownerUserName, string fileName, CancellationToken ct = default)
    {
        DeleteFileCore(_options.AvatarsSubPath, ownerUserName, fileName, ct);
        return Task.CompletedTask;
    }

    private async Task<Result<string>> SaveFileCoreAsync(
        string subPath,
        string ownerUserName,
        Stream content,
        string safeExtension,
        string filePrefix,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!IsValidPathSegment(ownerUserName))
        {
            return Result<string>.Failure(
                Error.Validation("storage.invalid_owner", "Owner username contains invalid path characters."));
        }

        if (string.IsNullOrWhiteSpace(safeExtension) || !AllowedExtensions.Contains(safeExtension))
        {
            return Result<string>.Failure(
                Error.Validation("storage.invalid_extension", "File extension is not allowed."));
        }

        var normalizedExtension = safeExtension.ToLowerInvariant();
        var baseDir = ResolveSubDirectory(subPath);
        var ownerDir = Path.Combine(baseDir, ownerUserName);

        if (!IsPathWithinDirectory(baseDir, ownerDir))
        {
            return Result<string>.Failure(
                Error.Validation("storage.invalid_path", "Resolved storage path escapes the allowed root directory."));
        }

        var fileName = $"{filePrefix}{Guid.NewGuid():N}{normalizedExtension}";
        var targetPath = Path.Combine(ownerDir, fileName);

        if (!IsPathWithinDirectory(baseDir, targetPath))
        {
            return Result<string>.Failure(
                Error.Validation("storage.invalid_path", "Resolved file path escapes the allowed root directory."));
        }

        Directory.CreateDirectory(ownerDir);

        await using var fileStream = new FileStream(
            targetPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await content.CopyToAsync(fileStream, ct);
        await fileStream.FlushAsync(ct);

        return Result<string>.Success(fileName);
    }

    private void DeleteFileCore(string subPath, string ownerUserName, string fileName, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!IsValidPathSegment(ownerUserName) || !IsValidPathSegment(fileName))
        {
            return;
        }

        var baseDir = ResolveSubDirectory(subPath);
        var targetPath = Path.Combine(baseDir, ownerUserName, fileName);

        if (!IsPathWithinDirectory(baseDir, targetPath))
        {
            return;
        }

        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }
    }

    private string ResolveSubDirectory(string subPath)
    {
        var webRoot = string.IsNullOrWhiteSpace(_options.WebRootPath)
            ? "wwwroot"
            : _options.WebRootPath;

        var segments = subPath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        var combined = webRoot;
        foreach (var segment in segments)
        {
            combined = Path.Combine(combined, segment);
        }

        return Path.GetFullPath(combined);
    }

    private static bool IsValidPathSegment(string segment)
    {
        if (string.IsNullOrWhiteSpace(segment))
        {
            return false;
        }

        if (segment.Contains("..", StringComparison.Ordinal) ||
            segment.Contains('/', StringComparison.Ordinal) ||
            segment.Contains('\\', StringComparison.Ordinal) ||
            segment.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        if (segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return false;
        }

        return string.Equals(Path.GetFileName(segment), segment, StringComparison.Ordinal);
    }

    private static bool IsPathWithinDirectory(string baseDir, string candidatePath)
    {
        var fullBase = Path.GetFullPath(baseDir);
        if (!fullBase.EndsWith(Path.DirectorySeparatorChar))
        {
            fullBase += Path.DirectorySeparatorChar;
        }

        var fullCandidate = Path.GetFullPath(candidatePath);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return fullCandidate.StartsWith(fullBase, comparison);
    }
}
