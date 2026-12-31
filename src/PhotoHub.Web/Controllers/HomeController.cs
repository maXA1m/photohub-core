using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Tags;
using PhotoHub.Web.ViewModels;

namespace PhotoHub.Web.Controllers;

public sealed class HomeController : Controller
{
    private readonly ITagService _tagService;

    public HomeController(ITagService tagService)
    {
        _tagService = tagService;
    }

    [HttpGet("")]
    public IActionResult Index()
    {
        return User.Identity?.IsAuthenticated == true
            ? View()
            : View("Cover");
    }

    [Authorize]
    [HttpGet("search")]
    public async Task<IActionResult> Search(CancellationToken ct)
    {
        var tags = await _tagService.GetAllAsync(ct);
        ViewData["Tags"] = tags;
        return View(tags);
    }

    [HttpGet("about")]
    public IActionResult About()
    {
        return View();
    }

    [HttpGet("Home/Error")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
        });
    }
}
