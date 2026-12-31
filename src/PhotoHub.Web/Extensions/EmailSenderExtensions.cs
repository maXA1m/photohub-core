using System.Text.Encodings.Web;
using PhotoHub.Application.Common.Interfaces;

namespace PhotoHub.Web.Extensions;

public static class EmailSenderExtensions
{
    public static Task SendEmailConfirmationAsync(
        this IEmailSender emailSender,
        string email,
        string link,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(emailSender);

        var encodedLink = HtmlEncoder.Default.Encode(link);
        return emailSender.SendEmailAsync(
            email,
            "Confirm your email",
            $"Please confirm your account by clicking this link: <a href='{encodedLink}'>Confirm Email</a>",
            ct);
    }
}
