using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;
using PhotoHub.Application.Tags;
using PhotoHub.Web.Extensions;

namespace PhotoHub.Web.Controllers.Api;

[ApiController]
[Route("api/tags")]
[AutoValidateAntiforgeryToken]
public sealed class TagsController : ControllerBase
{
    private const int DefaultTagNamePhotosPageSize = 16;
    private const int DefaultTagIdPhotosPageSize = 8;

    private readonly ITagService _tagService;
    private readonly IPhotoService _photoService;

    public TagsController(ITagService tagService, IPhotoService photoService)
    {
        _tagService = tagService;
        _photoService = photoService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TagDto>>> GetAll(CancellationToken ct = default)
    {
        var tags = await _tagService.GetAllAsync(ct);
        return Ok(tags);
    }

    [HttpGet("{name}")]
    public async Task<ActionResult<TagDto>> GetByName(string name, CancellationToken ct = default)
    {
        var result = await _tagService.GetByNameAsync(name, ct);
        return result.ToActionResult(this);
    }

    [HttpGet("{name}/photos")]
    public async Task<ActionResult<PagedResult<PhotoDto>>> GetPhotosByName(
        string name,
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultTagNamePhotosPageSize,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetByTagNameAsync(name, page, pageSize, ct);
        return result.ToActionResult(this);
    }

    [HttpGet("by-id/{tagId:int}/photos")]
    public async Task<ActionResult<PagedResult<PhotoDto>>> GetPhotosById(
        int tagId,
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultTagIdPhotosPageSize,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetByTagIdAsync(tagId, page, pageSize, ct);
        return result.ToActionResult(this);
    }
}
