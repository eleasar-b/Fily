using System.Runtime.CompilerServices;
using EByte.Fily.Contracts.Problems;
using EByte.Splicer.AspNetCore;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace EByte.Fily.Host.Problems;

/// <summary>Finds actions that answer with a code their <see cref="ProducesProblemsAttribute"/> does not name.</summary>
/// <remarks>
/// Reads the attributes where a request fails: Splicer takes a plug-in's endpoint off the request before the answer
/// is written. Only texts are kept until then, nothing of the plug-in.
/// </remarks>
/// <param name="next">Runs the action.</param>
internal sealed class ProblemDeclarationMiddleware(RequestDelegate next)
{
    private static readonly object _itemKey = new object();

    /// <summary>Runs the request and, if it fails, keeps the codes its action declares.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>A task that completes with the request.</returns>
    public async Task InvokeAsync(HttpContext httpContext)
    {
        var endpoint = httpContext.GetEndpoint();
        try
        {
            await next(httpContext);
        }
        catch
        {
            KeepDeclaration(httpContext, endpoint);
            throw;
        }

        // Splicer replaces a plug-in's endpoint once its action has run; if it is still there, Splicer answered itself, as the plug-in is unloading.
        var refusedBySplicer = endpoint?.Metadata.GetMetadata<PluginEndpointMetadata>() is not null && ReferenceEquals(httpContext.GetEndpoint(), endpoint);
        if (httpContext.Response.StatusCode >= StatusCodes.Status400BadRequest && !refusedBySplicer)
        {
            KeepDeclaration(httpContext, endpoint);
        }
    }

    /// <summary>Logs a warning if the request's action does not declare what it answers with.</summary>
    /// <param name="httpContext">The request.</param>
    /// <param name="problemException">What it answers with.</param>
    public static void Check(HttpContext httpContext, ProblemException problemException)
    {
        if (httpContext.Items[_itemKey] is not (string action, HashSet<string> declared))
        {
            // No action has run: another middleware refused the request, or it is an upload.
            return;
        }

        var undeclared = problemException.FieldProblems.Select(f => f.Type.Code).Append(problemException.Type.Code).Where(c => !declared.Contains(c)).ToList();
        if (undeclared.Count > 0)
        {
            ProblemLog.CodeNotDeclared(httpContext.RequestServices.GetRequiredService<ILogger<ProblemDeclarationMiddleware>>(), action, string.Join(", ", undeclared));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void KeepDeclaration(HttpContext httpContext, Endpoint? endpoint)
    {
        if (endpoint?.Metadata.GetMetadata<ControllerActionDescriptor>() is null)
        {
            return;
        }

        var declared = endpoint.Metadata.GetOrderedMetadata<ProducesProblemsAttribute>().SelectMany(p => p.GetProblemTypes()).Concat(FilyProblems.Always).Select(p => p.Code).ToHashSet();
        httpContext.Items[_itemKey] = (endpoint.DisplayName ?? "", declared);
    }
}
