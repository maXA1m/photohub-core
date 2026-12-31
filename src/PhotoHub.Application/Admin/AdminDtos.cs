using PhotoHub.Domain.Moderation;

namespace PhotoHub.Application.Admin;

public sealed record AdminStatsDto(
    int UsersCount,
    int PhotosCount,
    int CommentsCount,
    int LikesCount,
    int OpenPhotoReportsCount,
    int OpenUserReportsCount);

public sealed record AdminUserDto(
    int Id,
    string UserName,
    string? RealName,
    DateTimeOffset CreatedAtUtc,
    bool IsVerified,
    int PhotosCount);

public sealed record AdminPhotoReportDto(
    int Id,
    int PhotoId,
    string PhotoImageUrl,
    string PhotoOwnerUserName,
    int ReporterId,
    string ReporterUserName,
    string Reason,
    ReportStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    string? ResolvedByAdminUserName);

public sealed record AdminUserReportDto(
    int Id,
    int ReportedUserId,
    string ReportedUserName,
    int ReporterId,
    string ReporterUserName,
    string Reason,
    ReportStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    string? ResolvedByAdminUserName);

public sealed record AdminReportsDto(
    IReadOnlyList<AdminPhotoReportDto> PhotoReports,
    IReadOnlyList<AdminUserReportDto> UserReports);
