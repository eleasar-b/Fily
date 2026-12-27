using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.Diagnostics;

namespace EByte.Fily.Host.Problems;

/// <summary>
/// Answers what controllers, middleware and the tus endpoint throw, in the host and in plug-ins: expected errors
/// with their code, everything else as <see cref="FilyProblems.Unexpected"/>, logged with the trace id the client gets.
/// </summary>
/// <param name="logger">Logs unexpected errors.</param>
/// <param name="hostEnvironment">Tells whether this is a developer's machine, where clients also get the unexpected exception.</param>
internal sealed class ProblemExceptionHandler(ILogger<ProblemExceptionHandler> logger, IHostEnvironment hostEnvironment) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case ProblemException problemException:
                await ProblemResponse.WriteAsync(httpContext, problemException);
                break;
            case DataConflictException:
                await ProblemResponse.WriteAsync(httpContext, new ProblemException(FilyProblems.Conflict));
                break;
            case BadHttpRequestException badHttpRequestException:
                // The server's own refusals, such as a body over the size limit.
                await ProblemResponse.WriteAsync(httpContext, new ProblemException(FilyProblems.InvalidRequest), badHttpRequestException.StatusCode);
                break;
            default:
                ProblemLog.RequestFailed(logger, ProblemResponse.GetTraceId(httpContext), exception);
                await ProblemResponse.WriteAsync(httpContext, new ProblemException(FilyProblems.Unexpected), exceptionText: hostEnvironment.IsDevelopment() ? exception.ToString() : null);
                break;
        }

        return true;
    }
}
