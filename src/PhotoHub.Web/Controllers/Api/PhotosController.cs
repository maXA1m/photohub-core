using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Comments;
using PhotoHub.Application.Common.Models;
using PhotoHub.Application.Likes;
using PhotoHub.Application.Photos;
using PhotoHub.Web.Extensions;

namespace PhotoHub.Web.Controllers.Api;

[ApiController]
[Route("api/photos")]
[AutoValidateAntiforgeryToken]
public sealed class PhotosController : ControllerBase
{
    private const int DefaultPageSize = 8;

    private readonly IPhotoService _photoService;
    private readonly ILikeService _likeService;
    private readonly ICommentService _commentService;

    public PhotosController(
        IPhotoService photoService,
        ILikeService likeService,
        ICommentService commentService)
    {
        _photoService = photoService;
        _likeService = likeService;
        _commentService = commentService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<PhotoDto>>> GetExplore(
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultPageSize,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetExploreAsync(page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PhotoDto>> GetById(
        int id,
        [FromQuery] bool incrementViews = false,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetByIdAsync(id, incrementViews, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpGet("feed")]
    public async Task<ActionResult<PagedResult<PhotoDto>>> GetFeed(
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultPageSize,
        CancellationToken ct = default)
    {
        var result = await _photoService.GetFeedAsync(page, pageSize, ct);
        return result.ToActionResult(this);
    }

    [HttpGet("search")]
    public async Task<ActionResult<PagedResult<PhotoDto>>> Search(
        [FromQuery] string? q,
        [FromQuery] int? iso,
        [FromQuery] double? exposure,
        [FromQuery] double? aperture,
        [FromQuery] double? focalLength,
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultPageSize,
        CancellationToken ct = default)
    {
        var query = new PhotoSearchQuery(q, iso, exposure, aperture, focalLength, page, pageSize);
        var result = await _photoService.SearchAsync(query, ct);
        return Ok(result);
    }

    [Authorize]
    [HttpPost("{id:int}/bookmark")]
    public async Task<ActionResult> Bookmark(int id, CancellationToken ct = default)
    {
        var result = await _photoService.BookmarkAsync(id, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpDelete("{id:int}/bookmark")]
    public async Task<ActionResult> RemoveBookmark(int id, CancellationToken ct = default)
    {
        var result = await _photoService.RemoveBookmarkAsync(id, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpPost("{id:int}/reports")]
    public async Task<ActionResult> Report(
        int id,
        [FromBody] CreateReportRequest request,
        CancellationToken ct = default)
    {
        var result = await _photoService.ReportAsync(id, request.Reason, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpPost("{id:int}/likes")]
    public async Task<ActionResult> Like(int id, CancellationToken ct = default)
    {
        var result = await _likeService.LikeAsync(id, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpDelete("{id:int}/likes")]
    public async Task<ActionResult> Unlike(int id, CancellationToken ct = default)
    {
        var result = await _likeService.UnlikeAsync(id, ct);
        return result.ToActionResult(this);
    }

    [Authorize]
    [HttpPost("{id:int}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment(
        int id,
        [FromBody] AddCommentRequest request,
        CancellationToken ct = default)
    {
        var result = await _commentService.AddAsync(id, request.Text, ct);
        return result.ToCreatedResult(this, comment => $"/api/comments/{comment.Id}");
    }
}
