using PhotoHub.Application.Common.Models;

namespace PhotoHub.Application.Users;

public interface IUserService
{
    Task<UserSummaryDto?> GetCurrentUserAsync(CancellationToken ct = default);

    Task<ThemePreferenceDto> GetCurrentUserThemeAsync(CancellationToken ct = default);

    Task<PagedResult<UserSummaryDto>> GetAllAsync(int page, int pageSize, CancellationToken ct = default);

    Task<Result<UserProfileDto>> GetProfileAsync(string userName, CancellationToken ct = default);

    Task<Result<PagedResult<UserSummaryDto>>> GetBlockedAsync(int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<UserSummaryDto>> SearchAsync(string? query, int page, int pageSize, CancellationToken ct = default);

    Task<Result> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct = default);

    Task<Result<string>> UpdateAvatarAsync(
        Stream fileStream,
        string fileName,
        long fileLength,
        CancellationToken ct = default);

    Task<Result<ThemePreferenceDto>> UpdateThemeAsync(UpdateThemeRequest request, CancellationToken ct = default);

    Task<Result> FollowAsync(string targetUserName, CancellationToken ct = default);

    Task<Result> UnfollowAsync(string targetUserName, CancellationToken ct = default);

    Task<Result> BlockAsync(string targetUserName, CancellationToken ct = default);

    Task<Result> UnblockAsync(string targetUserName, CancellationToken ct = default);

    Task<Result> ReportAsync(string targetUserName, string reason, CancellationToken ct = default);
}
