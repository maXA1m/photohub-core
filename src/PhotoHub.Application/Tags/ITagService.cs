using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;

namespace PhotoHub.Application.Tags;

public interface ITagService
{
    Task<IReadOnlyList<TagDto>> GetAllAsync(CancellationToken ct = default);

    Task<Result<TagDto>> GetByNameAsync(string name, CancellationToken ct = default);
}
