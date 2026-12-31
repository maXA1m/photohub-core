using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Tags;
using PhotoHub.Application.Users;

namespace PhotoHub.Web.Controllers;

public sealed class TagsController : Controller
{
    private readonly ITagService _tagService;
    private readonly IUserService _userService;

    public TagsController(ITagService tagService, IUserService userService)
    {
        _tagService = tagService;
        _userService = userService;
    }

    [HttpGet("tag/{name}")]
    public async Task<IActionResult> Details(string name, CancellationToken ct)
    {
        var result = await _tagService.GetByNameAsync(name, ct);
        if (result.IsFailure)
        {
            return NotFound();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            ViewData["CurrentUser"] = await _userService.GetCurrentUserAsync(ct);
        }

        return View(result.Value);
    }
}
