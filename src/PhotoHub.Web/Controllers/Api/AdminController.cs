using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Application.Admin;
using PhotoHub.Application.Common.Models;
using PhotoHub.Web.Authorization;
using PhotoHub.Web.Extensions;

namespace PhotoHub.Web.Controllers.Api;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
[AutoValidateAntiforgeryToken]
public sealed class AdminController : ControllerBase
{
    private const int DefaultUsersPageSize = 20;

    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    [HttpGet("stats")]
    public async Task<ActionResult<AdminStatsDto>> GetStats(CancellationToken ct = default)
    {
        var result = await _adminService.GetStatsAsync(ct);
        return result.ToActionResult(this);
    }

    [HttpGet("users")]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> GetUsers(
        [FromQuery] int page = 0,
        [FromQuery] int pageSize = DefaultUsersPageSize,
        CancellationToken ct = default)
    {
        var result = await _adminService.GetUsersAsync(page, pageSize, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("users/{userId:int}/verify")]
    public async Task<ActionResult<VerificationStatusResponse>> ToggleVerification(
        int userId,
        CancellationToken ct = default)
    {
        var result = await _adminService.ToggleVerificationAsync(userId, ct);
        if (result.IsFailure)
        {
            return result.Error!.ToProblemResult(this);
        }

        return Ok(new VerificationStatusResponse(result.Value));
    }

    [HttpGet("reports")]
    public async Task<ActionResult<AdminReportsDto>> GetReports(
        [FromQuery] bool openOnly = true,
        CancellationToken ct = default)
    {
        var result = await _adminService.GetReportsAsync(openOnly, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("reports/photos/{reportId:int}/resolve")]
    public async Task<ActionResult> ResolvePhotoReport(int reportId, CancellationToken ct = default)
    {
        var result = await _adminService.ResolvePhotoReportAsync(reportId, dismiss: false, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("reports/photos/{reportId:int}/dismiss")]
    public async Task<ActionResult> DismissPhotoReport(int reportId, CancellationToken ct = default)
    {
        var result = await _adminService.ResolvePhotoReportAsync(reportId, dismiss: true, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("reports/users/{reportId:int}/resolve")]
    public async Task<ActionResult> ResolveUserReport(int reportId, CancellationToken ct = default)
    {
        var result = await _adminService.ResolveUserReportAsync(reportId, dismiss: false, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("reports/users/{reportId:int}/dismiss")]
    public async Task<ActionResult> DismissUserReport(int reportId, CancellationToken ct = default)
    {
        var result = await _adminService.ResolveUserReportAsync(reportId, dismiss: true, ct);
        return result.ToActionResult(this);
    }
}
