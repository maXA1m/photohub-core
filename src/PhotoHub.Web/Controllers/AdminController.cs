using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Web.Authorization;

namespace PhotoHub.Web.Controllers;

[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class AdminController : Controller
{
    [HttpGet("admin")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet("admin/stats")]
    public IActionResult Stats()
    {
        return View();
    }

    [HttpGet("admin/users")]
    public IActionResult Users()
    {
        return View();
    }

    [HttpGet("admin/reports")]
    public IActionResult Reports()
    {
        return View();
    }
}
