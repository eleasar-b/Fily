using EByte.Fily.Plugins.Files.Access;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>Turns the file service's exceptions into problem responses with a fitting status code.</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class FilesExceptionFilterAttribute : ExceptionFilterAttribute
{
    /// <inheritdoc />
    public override void OnException(ExceptionContext context)
    {
        int? statusCode = context.Exception switch
        {
            NodeNotFoundException => StatusCodes.Status404NotFound,
            AccessDeniedException => StatusCodes.Status403Forbidden,
            NameConflictException => StatusCodes.Status409Conflict,
            ArgumentException => StatusCodes.Status400BadRequest,
            _ => null,
        };
        if (statusCode is not null)
        {
            var problemDetails = new ProblemDetails { Status = statusCode, Detail = context.Exception.Message };
            context.Result = new ObjectResult(problemDetails) { StatusCode = statusCode };
        }
    }
}
