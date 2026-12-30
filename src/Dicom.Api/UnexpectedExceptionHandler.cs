using Microsoft.AspNetCore.Diagnostics;

namespace Dicom.Api;

/// <summary>
/// Answers every unexpected error with a neutral ProblemDetails.
/// An exception message may contain data from a file, so it goes neither into the response nor into the log (REQ-014).
/// </summary>
public sealed class UnexpectedExceptionHandler(
    IProblemDetailsService problemDetails, ILogger<UnexpectedExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The type and the stack trace show the place in the code, but no values.
        logger.LogError(
            "Unexpected {ExceptionType}, trace {TraceId}\n{StackTrace}",
            exception.GetType().FullName, httpContext.TraceIdentifier, exception.StackTrace);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status500InternalServerError, Title = "An unexpected error occurred." },
        });
        return true;
    }
}
