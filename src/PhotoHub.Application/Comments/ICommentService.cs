using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;

namespace PhotoHub.Application.Comments;

public interface ICommentService
{
    Task<Result<CommentDto>> AddAsync(int photoId, string text, CancellationToken ct = default);

    Task<Result> DeleteAsync(int commentId, CancellationToken ct = default);
}
