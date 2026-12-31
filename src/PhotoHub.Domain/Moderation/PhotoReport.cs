using PhotoHub.Domain.Common;
using PhotoHub.Domain.Photos;
using PhotoHub.Domain.Users;

namespace PhotoHub.Domain.Moderation;

public sealed class PhotoReport : AggregateRoot
{
    public const int MaxReasonLength = 500;

    private PhotoReport()
    {
    }

    public int ReporterId { get; private set; }

    public User Reporter { get; private set; } = null!;

    public int PhotoId { get; private set; }

    public Photo Photo { get; private set; } = null!;

    public string Reason { get; private set; } = null!;

    public ReportStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ResolvedAtUtc { get; private set; }

    public int? ResolvedByAdminId { get; private set; }

    public User? ResolvedByAdmin { get; private set; }

    public static PhotoReport Create(int reporterId, int photoId, string reason, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(reporterId, "user.invalid_id", "Reporter id must be positive.");
        Guard.AgainstNonPositive(photoId, "photo.invalid_id", "Photo id must be positive.");

        var normalizedReason = Guard.AgainstNullOrWhiteSpace(
            reason,
            "moderation.empty_reason",
            "Report reason is required.");

        Guard.AgainstMaxLength(
            normalizedReason,
            MaxReasonLength,
            "moderation.reason_too_long",
            $"Report reason must not exceed {MaxReasonLength} characters.");

        return new PhotoReport
        {
            ReporterId = reporterId,
            PhotoId = photoId,
            Reason = normalizedReason,
            Status = ReportStatus.Open,
            CreatedAtUtc = createdAtUtc,
        };
    }

    public void Resolve(int adminUserId, DateTimeOffset now)
    {
        Close(ReportStatus.Resolved, adminUserId, now);
    }

    public void Dismiss(int adminUserId, DateTimeOffset now)
    {
        Close(ReportStatus.Dismissed, adminUserId, now);
    }

    private void Close(ReportStatus targetStatus, int adminUserId, DateTimeOffset now)
    {
        Guard.AgainstNonPositive(adminUserId, "user.invalid_admin_id", "Admin user id must be positive.");

        if (Status != ReportStatus.Open)
        {
            throw new DomainException("moderation.report_already_closed", "Report has already been closed.");
        }

        Status = targetStatus;
        ResolvedByAdminId = adminUserId;
        ResolvedAtUtc = now;
    }
}
