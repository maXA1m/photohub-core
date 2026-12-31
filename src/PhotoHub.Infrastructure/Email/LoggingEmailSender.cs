using Microsoft.Extensions.Logging;
using PhotoHub.Application.Common.Interfaces;

namespace PhotoHub.Infrastructure.Email;

public sealed partial class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        LogEmailSimulated(_logger, toEmail, subject);

        return Task.CompletedTask;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Email sending simulated for recipient {Recipient} with subject {Subject}. Body omitted from logs.")]
    private static partial void LogEmailSimulated(ILogger logger, string recipient, string subject);
}
