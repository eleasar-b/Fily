using System.Diagnostics;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Problems;

/// <summary>Builds and writes the one shape of every failed API request: Problem Details (RFC 9457) with a code.</summary>
internal static class ProblemResponse
{
    /// <summary>The media type of Problem Details.</summary>
    public const string ContentType = "application/problem+json";

    private const string TypePrefix = "urn:fily:problem:";

    /// <summary>Builds the response's body.</summary>
    /// <param name="httpContext">The request.</param>
    /// <param name="problemException">The error.</param>
    /// <param name="status">The status code, if it is not the one of the error's type.</param>
    /// <returns>The body.</returns>
    public static ProblemDetails Create(HttpContext httpContext, ProblemException problemException, int? status = null)
    {
        ProblemDeclarationMiddleware.Check(httpContext, problemException);
        var problemDetails = new ProblemDetails
        {
            Type = TypePrefix + problemException.Type.Code,
            Status = status ?? problemException.Type.Status,
            Detail = problemException.Message,
        };
        problemDetails.Extensions["code"] = problemException.Type.Code;
        if (ToDictionary(problemException.Parameters) is { } parameters)
        {
            problemDetails.Extensions["params"] = parameters;
        }

        if (problemException.FieldProblems.Count > 0)
        {
            problemDetails.Extensions["errors"] = problemException.FieldProblems
                .Select(f => new FieldProblemResponse(f.Field, f.Type.Code, f.Type.Describe(f.Parameters), ToDictionary(f.Parameters)))
                .ToList();
        }

        problemDetails.Extensions["traceId"] = GetTraceId(httpContext);
        return problemDetails;
    }

    /// <summary>Writes an error as the response.</summary>
    /// <param name="httpContext">The request.</param>
    /// <param name="problemException">The error.</param>
    /// <param name="status">The status code, if it is not the one of the error's type.</param>
    /// <param name="exceptionText">The unexpected exception with its stack trace, for developers only.</param>
    /// <returns>A task that completes when the response is written.</returns>
    public static Task WriteAsync(HttpContext httpContext, ProblemException problemException, int? status = null, string? exceptionText = null)
    {
        var problemDetails = Create(httpContext, problemException, status);
        if (exceptionText is not null)
        {
            problemDetails.Extensions["exception"] = exceptionText;
        }

        httpContext.Response.StatusCode = problemDetails.Status!.Value;
        return httpContext.Response.WriteAsJsonAsync(problemDetails, options: null, ContentType, httpContext.RequestAborted);
    }

    /// <summary>Gets the id that finds the request in logs and traces.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>The id.</returns>
    public static string GetTraceId(HttpContext httpContext)
    {
        return Activity.Current?.Id ?? httpContext.TraceIdentifier;
    }

    private static Dictionary<string, object>? ToDictionary(IReadOnlyList<ProblemParameter> problemParameters)
    {
        return problemParameters.Count > 0 ? problemParameters.ToDictionary(p => p.Name, p => p.Value) : null;
    }
}
