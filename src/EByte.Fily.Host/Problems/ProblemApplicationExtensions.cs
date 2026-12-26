using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Hosting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Problems;

/// <summary>Makes every failed API request answer with Problem Details and a code.</summary>
internal static class ProblemApplicationExtensions
{
    /// <summary>Registers what <see cref="UseFilyProblems"/> and the controllers need.</summary>
    /// <param name="services">The host's services.</param>
    public static void AddFilyProblems(this IServiceCollection services)
    {
        services.AddExceptionHandler<ProblemExceptionHandler>();
        services.Configure<ExceptionHandlerOptions>(exceptionHandlerOptions => exceptionHandlerOptions.ExceptionHandler = WriteUnexpectedAsync);
        services.Configure<ApiBehaviorOptions>(apiBehaviorOptions =>
        {
            // Results like NotFound() stay empty here and get their body from the status code pages, as all empty answers do.
            apiBehaviorOptions.SuppressMapClientErrors = true;
            apiBehaviorOptions.InvalidModelStateResponseFactory = InvalidModelStateProblem.Create;
        });
    }

    /// <summary>Answers exceptions and empty error responses of everything after it in the pipeline.</summary>
    /// <param name="webApplication">The application.</param>
    public static void UseFilyProblems(this WebApplication webApplication)
    {
        webApplication.UseExceptionHandler();
        webApplication.UseStatusCodePages(WriteEmptyResponseAsync);
    }

    private static Task WriteUnexpectedAsync(HttpContext httpContext)
    {
        // The exception middleware has logged the exception; this ties it to the id the client reports.
        var logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ProblemResponse));
        ProblemLog.RequestFailed(logger, httpContext.Request.Method, httpContext.Request.Path, ProblemResponse.GetTraceId(httpContext));
        return ProblemResponse.WriteAsync(httpContext, new ProblemException(FilyProblems.Unexpected));
    }

    private static Task WriteEmptyResponseAsync(StatusCodeContext statusCodeContext)
    {
        var httpContext = statusCodeContext.HttpContext;
        if (!httpContext.Request.IsApiRequest())
        {
            return Task.CompletedTask;
        }

        var problemType = httpContext.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => FilyProblems.SignInRequired,
            StatusCodes.Status403Forbidden => FilyProblems.Forbidden,
            StatusCodes.Status404NotFound => FilyProblems.NotFound,
            StatusCodes.Status409Conflict => FilyProblems.Conflict,
            >= StatusCodes.Status500InternalServerError => FilyProblems.Unexpected,
            _ => FilyProblems.InvalidRequest,
        };
        return ProblemResponse.WriteAsync(httpContext, new ProblemException(problemType), httpContext.Response.StatusCode);
    }
}
