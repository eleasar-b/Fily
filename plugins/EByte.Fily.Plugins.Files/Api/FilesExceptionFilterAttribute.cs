using EByte.Fily.Contracts.Data;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Sharing;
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
            AccessDeniedException or ShareLinkLockedException => StatusCodes.Status403Forbidden,
            TooManyAttemptsException => StatusCodes.Status429TooManyRequests,
            NameConflictException or DataConflictException => StatusCodes.Status409Conflict,
            QuotaExceededException => StatusCodes.Status507InsufficientStorage,
            ArgumentException => StatusCodes.Status400BadRequest,
            _ => null,
        };
        if (statusCode is not null)
        {
            var problemDetails = new ProblemDetails { Status = statusCode, Detail = GetDetail(context.Exception) };
            context.Result = new ObjectResult(problemDetails) { StatusCode = statusCode };
        }
    }

    /// <summary>The exception's message, without the parameter name that .NET appends to an <see cref="ArgumentException"/>'s: people read it.</summary>
    private static string GetDetail(Exception exception)
    {
        var message = exception.Message;
        var suffix = exception is ArgumentException { ParamName: { } paramName } ? $" (Parameter '{paramName}')" : string.Empty;
        return message.EndsWith(suffix, StringComparison.Ordinal) ? message[..^suffix.Length] : message;
    }
}
