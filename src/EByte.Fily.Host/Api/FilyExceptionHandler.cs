using EByte.Fily.Host.Files;
using Microsoft.AspNetCore.Diagnostics;

namespace EByte.Fily.Host.Api;

/// <summary>Turns the file service's exceptions into problem responses with a fitting status code.</summary>
internal sealed class FilyExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;

    /// <summary>Creates the handler.</summary>
    /// <param name="problemDetailsService">Writes the problem responses.</param>
    public FilyExceptionHandler(IProblemDetailsService problemDetailsService)
    {
        _problemDetailsService = problemDetailsService;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? statusCode = exception switch
        {
            NodeNotFoundException => StatusCodes.Status404NotFound,
            NameConflictException => StatusCodes.Status409Conflict,
            ArgumentException => StatusCodes.Status400BadRequest,
            _ => null,
        };
        if (statusCode is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = statusCode.Value;
        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = statusCode, Detail = exception.Message },
        });
    }
}
