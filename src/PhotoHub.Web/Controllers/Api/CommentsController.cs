using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Comments;
using PhotoHub.Web.Extensions;

namespace PhotoHub.Web.Controllers.Api;

[ApiController]
[Route("api/comments")]
[AutoValidateAntiforgeryToken]
public sealed class CommentsController : ControllerBase
{
    private readonly ICommentService _commentService;

    public CommentsController(ICommentService commentService)
    {
        _commentService = commentService;
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult> Delete(int id, CancellationToken ct = default)
    {
        var result = await _commentService.DeleteAsync(id, ct);
        return result.ToActionResult(this);
    }
}
