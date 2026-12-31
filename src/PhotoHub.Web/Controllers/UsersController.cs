using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Users;

namespace PhotoHub.Web.Controllers;

public sealed class UsersController : Controller
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet("users/{userName}")]
    public async Task<IActionResult> Details(string userName, CancellationToken ct)
    {
        var result = await _userService.GetProfileAsync(userName, ct);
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
