using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Photos;
using PhotoHub.Application.Users;
using PhotoHub.Web.Extensions;

namespace PhotoHub.Web.Controllers.Api;

[ApiController]
[Route("api/users")]
[AutoValidateAntiforgeryToken]
public sealed class UsersController : ControllerBase
{
    private const int DefaultUsersPageSize = 8;
    private const int DefaultSearchPageSize = 12;
    private const int DefaultUserPhotosPageSize = 4;
    private const int DefaultBookmarksPageSize = 8;
    private const int DefaultBlocksPageSize = 12;

    private readonly IUserService _userService;
    private readonly IPhotoService _photoService;

    public UsersController(IUserService userService, IPhotoService photoService)
    {
        _userService = userService;
        _photoService = photoService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserSummaryDto>>> GetAll(
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultUsersPageSize,
        CancellationToken ct = default)
    {
        var result = await _userService.GetAllAsync(page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("search")]
    public async Task<ActionResult<PagedResult<UserSummaryDto>>> Search(
        [FromQuery] string? q,
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultSearchPageSize,
        CancellationToken ct = default)
    {
        var result = await _userService.SearchAsync(q, page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("{userName}")]
    public async Task<ActionResult<UserProfileDto>> GetProfile(
        string userName,
        CancellationToken ct = default)
    {
        var result = await _userService.GetProfileAsync(userName, ct);
        return result.ToActionResult(this);
    }

    [HttpGet("{userName}/photos")]
    public async Task<ActionResult<PagedResult<PhotoDto>>> GetPhotos(
        string userName,
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultUserPhotosPageSize,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetByUserAsync(userName, page, pageSize, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpGet("me/bookmarks")]
    public async Task<ActionResult<PagedResult<PhotoDto>>> GetMyBookmarks(
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultBookmarksPageSize,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetBookmarksAsync(page, pageSize, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpGet("me/blocks")]
    public async Task<ActionResult<PagedResult<UserSummaryDto>>> GetMyBlocks(
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultBlocksPageSize,
        CancellationToken ct = default)
    {
        var result = await _userService.GetBlockedAsync(page, pageSize, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpPost("{userName}/follow")]
    public async Task<ActionResult> Follow(string userName, CancellationToken ct = default)
    {
        var result = await _userService.FollowAsync(userName, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpDelete("{userName}/follow")]
    public async Task<ActionResult> Unfollow(string userName, CancellationToken ct = default)
    {
        var result = await _userService.UnfollowAsync(userName, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpPost("{userName}/block")]
    public async Task<ActionResult> Block(string userName, CancellationToken ct = default)
    {
        var result = await _userService.BlockAsync(userName, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpDelete("{userName}/block")]
    public async Task<ActionResult> Unblock(string userName, CancellationToken ct = default)
    {
        var result = await _userService.UnblockAsync(userName, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpPost("{userName}/reports")]
    public async Task<ActionResult> Report(
        string userName,
        [FromBody] CreateReportRequest request,
        CancellationToken ct = default)
    {
        var result = await _userService.ReportAsync(userName, request.Reason, ct);
        return result.ToActionResult(this);
    }
}
