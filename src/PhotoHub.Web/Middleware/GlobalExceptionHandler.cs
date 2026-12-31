using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PhotoHub.Domain.Common;

namespace PhotoHub.Web.Middleware;

public sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private const int ClientClosedRequestStatusCode = 499;

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment = environment;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            LogRequestCanceled(_logger, httpContext.Request.Path);
            httpContext.Response.StatusCode = ClientClosedRequestStatusCode;
            return true;
        }

        ProblemDetails problemDetails;
        if (exception is DomainException domainException)
        {
            LogDomainViolation(_logger, domainException.Code, domainException.Message);
            problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Domain rule violation",
                Detail = domainException.Message,
                Instance = httpContext.Request.Path,
            };
            problemDetails.Extensions["code"] = domainException.Code;
        }
        else
        {
            LogUnhandledException(_logger, exception, httpContext.Request.Path);
            problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred",
                Detail = _environment.IsDevelopment()
                    ? exception.Message
                    : "An unexpected error occurred while processing your request.",
                Instance = httpContext.Request.Path,
            };
        }

        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        var wrote = await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception,
        });

        if (!wrote)
        {
            await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Request was canceled by the client for path {Path}.")]
    private static partial void LogRequestCanceled(ILogger logger, PathString path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Domain exception ({Code}): {Message}")]
    private static partial void LogDomainViolation(ILogger logger, string code, string message);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing request for path {Path}.")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, PathString path);
}
