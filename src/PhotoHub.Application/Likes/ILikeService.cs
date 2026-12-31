using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Likes;

public interface ILikeService
{
    Task<Result> LikeAsync(int photoId, CancellationToken ct = default);

    Task<Result> UnlikeAsync(int photoId, CancellationToken ct = default);
}
