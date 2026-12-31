using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;

namespace PhotoHub.Application.Tags;

public sealed class TagService : ITagService
{
    private readonly IApplicationDbContext _db;

    public TagService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<TagDto>> GetAllAsync(CancellationToken ct = default)
    {
        return await _db.Tags
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TagDto(t.Id, t.Name))
            .ToListAsync(ct);
    }

    public async Task<Result<TagDto>> GetByNameAsync(string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result<TagDto>.Failure(Error.NotFound("tag.not_found", "Tag was not found."));
        }

        var normalized = name.Trim().ToLowerInvariant();
        var tag = await _db.Tags
            .AsNoTracking()
            .Where(t => t.Name == normalized)
            .Select(t => new TagDto(t.Id, t.Name))
            .FirstOrDefaultAsync(ct);

        if (tag is null)
        {
            return Result<TagDto>.Failure(Error.NotFound("tag.not_found", "Tag was not found."));
        }

        return Result<TagDto>.Success(tag);
    }
}
