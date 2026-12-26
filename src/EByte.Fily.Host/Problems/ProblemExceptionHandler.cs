using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.Diagnostics;

namespace EByte.Fily.Host.Problems;

/// <summary>
/// Answers the expected errors that controllers, middleware and the tus endpoint throw, in the host and in
/// plug-ins. Everything else is left to the exception middleware, which logs it.
/// </summary>
internal sealed class ProblemExceptionHandler : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case ProblemException problemException:
                await ProblemResponse.WriteAsync(httpContext, problemException);
                return true;
            case DataConflictException:
                await ProblemResponse.WriteAsync(httpContext, new ProblemException(FilyProblems.Conflict));
                return true;
            case BadHttpRequestException badHttpRequestException:
                // The server's own refusals, such as a body over the size limit.
                await ProblemResponse.WriteAsync(httpContext, new ProblemException(FilyProblems.InvalidRequest), badHttpRequestException.StatusCode);
                return true;
            default:
                return false;
        }
    }
}
