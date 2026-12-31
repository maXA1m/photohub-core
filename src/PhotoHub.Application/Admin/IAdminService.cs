using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Admin;

public interface IAdminService
{
    Task<Result<AdminStatsDto>> GetStatsAsync(CancellationToken ct = default);

    Task<Result<PagedResult<AdminUserDto>>> GetUsersAsync(int page, int pageSize, CancellationToken ct = default);

    Task<Result<bool>> ToggleVerificationAsync(int targetUserId, CancellationToken ct = default);

    Task<Result<AdminReportsDto>> GetReportsAsync(bool openOnly = true, CancellationToken ct = default);

    Task<Result> ResolvePhotoReportAsync(int reportId, bool dismiss = false, CancellationToken ct = default);

    Task<Result> ResolveUserReportAsync(int reportId, bool dismiss = false, CancellationToken ct = default);
}
