using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Web.Controllers.Api;

public sealed record AddCommentRequest(
    [property: Required]
    [property: StringLength(Comment.MaxTextLength)]
    string Text);

public sealed record CreateReportRequest(
    [property: Required]
    [property: StringLength(PhotoReport.MaxReasonLength)]
    string Reason);

public sealed record VerificationStatusResponse(bool IsVerified);
