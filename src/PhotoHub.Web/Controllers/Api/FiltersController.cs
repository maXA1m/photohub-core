using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Photos;

namespace PhotoHub.Web.Controllers.Api;

[ApiController]
[Route("api/filters")]
public sealed class FiltersController : ControllerBase
{
    private readonly IPhotoService _photoService;

    public FiltersController(IPhotoService photoService)
    {
        _photoService = photoService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FilterDto>>> GetAll(CancellationToken ct = default)
    {
        var filters = await _photoService.GetFiltersAsync(ct);
        return Ok(filters);
    }
}
