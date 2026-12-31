using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Common.Interfaces;

public interface IFileStorage
{
    Task<Result<string>> SavePhotoAsync(
        string ownerUserName,
        Stream content,
        string safeExtension,
        CancellationToken ct = default);

    Task<Result<string>> SaveAvatarAsync(
        string ownerUserName,
        Stream content,
        string safeExtension,
        CancellationToken ct = default);

    Task DeletePhotoAsync(string ownerUserName, string fileName, CancellationToken ct = default);

    Task DeleteAvatarAsync(string ownerUserName, string fileName, CancellationToken ct = default);
}
