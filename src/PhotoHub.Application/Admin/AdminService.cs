using Microsoft.EntityFrameworkCore;
using PhotoHub.Application.Common.Helpers;
using PhotoHub.Application.Common.Interfaces;
using PhotoHub.Application.Common.Models;
using PhotoHub.Domain.Common;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Admin;

public sealed class AdminService : IAdminService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public AdminService(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        TimeProvider timeProvider)
    {
        _db = db;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminStatsDto>> GetStatsAsync(CancellationToken ct = default)
    {
        var adminCheck = await EnsureAdminAsync(ct);
        if (adminCheck.IsFailure)
        {
            return Result<AdminStatsDto>.Failure(adminCheck.Error!);
        }

        var usersCount = await _db.AppUsers.AsNoTracking().CountAsync(ct);
        var photosCount = await _db.Photos.AsNoTracking().CountAsync(ct);
        var commentsCount = await _db.Comments.AsNoTracking().CountAsync(ct);
        var likesCount = await _db.Likes.AsNoTracking().CountAsync(ct);
        var openPhotoReportsCount = await _db.PhotoReports
            .AsNoTracking()
            .CountAsync(r => r.Status == ReportStatus.Open, ct);
        var openUserReportsCount = await _db.UserReports
            .AsNoTracking()
            .CountAsync(r => r.Status == ReportStatus.Open, ct);

        return Result<AdminStatsDto>.Success(new AdminStatsDto(
            UsersCount: usersCount,
            PhotosCount: photosCount,
            CommentsCount: commentsCount,
            LikesCount: likesCount,
            OpenPhotoReportsCount: openPhotoReportsCount,
            OpenUserReportsCount: openUserReportsCount));
    }

    public async Task<Result<PagedResult<AdminUserDto>>> GetUsersAsync(
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var adminCheck = await EnsureAdminAsync(ct);
        if (adminCheck.IsFailure)
        {
            return Result<PagedResult<AdminUserDto>>.Failure(adminCheck.Error!);
        }

        var (normalizedPage, normalizedPageSize) = PaginationHelper.Normalize(page, pageSize, defaultPageSize: 20);

        var query = _db.AppUsers
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAtUtc)
            .ThenBy(u => u.Id);

        var totalCount = await query.CountAsync(ct);
        if (totalCount == 0)
        {
            return Result<PagedResult<AdminUserDto>>.Success(
                PaginationHelper.Empty<AdminUserDto>(normalizedPage, normalizedPageSize));
        }

        var items = await query
            .Skip(normalizedPage * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(u => new AdminUserDto(
                u.Id,
                u.UserName,
                u.Profile.RealName,
                u.CreatedAtUtc,
                u.Verification != null,
                u.Photos.Count))
            .ToListAsync(ct);

        return Result<PagedResult<AdminUserDto>>.Success(
            PaginationHelper.Create(items, normalizedPage, normalizedPageSize, totalCount));
    }

    public async Task<Result<bool>> ToggleVerificationAsync(int targetUserId, CancellationToken ct = default)
    {
        var adminCheck = await EnsureAdminAsync(ct);
        if (adminCheck.IsFailure)
        {
            return Result<bool>.Failure(adminCheck.Error!);
        }

        var userExists = await _db.AppUsers
            .AsNoTracking()
            .AnyAsync(u => u.Id == targetUserId, ct);

        if (!userExists)
        {
            return Result<bool>.Failure(Error.NotFound("user.not_found", "User was not found."));
        }

        var existing = await _db.UserVerifications
            .FirstOrDefaultAsync(v => v.UserId == targetUserId, ct);

        if (existing is not null)
        {
            _db.UserVerifications.Remove(existing);
            await _db.SaveChangesAsync(ct);
            return Result<bool>.Success(false);
        }

        var verification = UserVerification.Create(
            targetUserId,
            adminCheck.Value,
            _timeProvider.GetUtcNow());

        _db.UserVerifications.Add(verification);
        await _db.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    public async Task<Result<AdminReportsDto>> GetReportsAsync(bool openOnly = true, CancellationToken ct = default)
    {
        var adminCheck = await EnsureAdminAsync(ct);
        if (adminCheck.IsFailure)
        {
            return Result<AdminReportsDto>.Failure(adminCheck.Error!);
        }

        IQueryable<PhotoReport> photoReportsQuery = _db.PhotoReports.AsNoTracking();
        IQueryable<UserReport> userReportsQuery = _db.UserReports.AsNoTracking();

        if (openOnly)
        {
            photoReportsQuery = photoReportsQuery.Where(r => r.Status == ReportStatus.Open);
            userReportsQuery = userReportsQuery.Where(r => r.Status == ReportStatus.Open);
        }

        var photoReportRows = await photoReportsQuery
            .OrderByDescending(r => r.CreatedAtUtc)
            .ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.PhotoId,
                PhotoFileName = r.Photo.FileName,
                PhotoOwnerUserName = r.Photo.Owner.UserName,
                r.ReporterId,
                ReporterUserName = r.Reporter.UserName,
                r.Reason,
                r.Status,
                r.CreatedAtUtc,
                r.ResolvedAtUtc,
                ResolvedByAdminUserName = r.ResolvedByAdmin != null ? r.ResolvedByAdmin.UserName : null,
            })
            .ToListAsync(ct);

        var photoReports = photoReportRows
            .Select(r => new AdminPhotoReportDto(
                r.Id,
                r.PhotoId,
                MediaUrlHelper.GetPhotoUrl(r.PhotoOwnerUserName, r.PhotoFileName),
                r.PhotoOwnerUserName,
                r.ReporterId,
                r.ReporterUserName,
                r.Reason,
                r.Status,
                r.CreatedAtUtc,
                r.ResolvedAtUtc,
                r.ResolvedByAdminUserName))
            .ToList();

        var userReports = await userReportsQuery
            .OrderByDescending(r => r.CreatedAtUtc)
            .ThenByDescending(r => r.Id)
            .Select(r => new AdminUserReportDto(
                r.Id,
                r.ReportedUserId,
                r.ReportedUser.UserName,
                r.ReporterId,
                r.Reporter.UserName,
                r.Reason,
                r.Status,
                r.CreatedAtUtc,
                r.ResolvedAtUtc,
                r.ResolvedByAdmin != null ? r.ResolvedByAdmin.UserName : null))
            .ToListAsync(ct);

        return Result<AdminReportsDto>.Success(new AdminReportsDto(photoReports, userReports));
    }

    public async Task<Result> ResolvePhotoReportAsync(
        int reportId,
        bool dismiss = false,
        CancellationToken ct = default)
    {
        var adminCheck = await EnsureAdminAsync(ct);
        if (adminCheck.IsFailure)
        {
            return Result.Failure(adminCheck.Error!);
        }

        var report = await _db.PhotoReports.FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null)
        {
            return Result.Failure(Error.NotFound("moderation.report_not_found", "Photo report was not found."));
        }

        try
        {
            var now = _timeProvider.GetUtcNow();
            if (dismiss)
            {
                report.Dismiss(adminCheck.Value, now);
            }
            else
            {
                report.Resolve(adminCheck.Value, now);
            }

            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Conflict(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    public async Task<Result> ResolveUserReportAsync(
        int reportId,
        bool dismiss = false,
        CancellationToken ct = default)
    {
        var adminCheck = await EnsureAdminAsync(ct);
        if (adminCheck.IsFailure)
        {
            return Result.Failure(adminCheck.Error!);
        }

        var report = await _db.UserReports.FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null)
        {
            return Result.Failure(Error.NotFound("moderation.report_not_found", "User report was not found."));
        }

        try
        {
            var now = _timeProvider.GetUtcNow();
            if (dismiss)
            {
                report.Dismiss(adminCheck.Value, now);
            }
            else
            {
                report.Resolve(adminCheck.Value, now);
            }

            await _db.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result.Failure(Error.Conflict(ex.Code, ex.Message));
        }

        return Result.Success();
    }

    private async Task<Result<int>> EnsureAdminAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Result<int>.Failure(
                Error.Unauthorized("auth.unauthorized", "Authentication is required."));
        }

        if (!_currentUser.IsAdmin)
        {
            return Result<int>.Failure(
                Error.Forbidden("admin.forbidden", "Administrator privileges are required."));
        }

        var adminUserId = await _currentUser.GetDomainUserIdAsync(ct);
        if (!adminUserId.HasValue)
        {
            return Result<int>.Failure(
                Error.Unauthorized("auth.unauthorized", "Administrator account was not found."));
        }

        return Result<int>.Success(adminUserId.Value);
    }
}
