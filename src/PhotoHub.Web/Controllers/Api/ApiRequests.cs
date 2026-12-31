using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Web.Controllers.Api;

public sealed record AddCommentRequest
{
    [Required]
    [StringLength(Comment.MaxTextLength)]
    public string Text { get; init; } = string.Empty;
}

public sealed record CreateReportRequest
{
    [Required]
    [StringLength(PhotoReport.MaxReasonLength)]
    public string Reason { get; init; } = string.Empty;
}

public sealed record VerificationStatusResponse(bool IsVerified);
