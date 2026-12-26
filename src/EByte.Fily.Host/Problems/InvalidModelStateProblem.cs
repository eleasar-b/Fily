using System.Text.Json;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EByte.Fily.Host.Problems;

/// <summary>
/// Answers requests whose values do not fit an action's parameters. ASP.NET Core's own texts name C#
/// parameters and .NET types, so only the fields are taken over.
/// </summary>
internal static class InvalidModelStateProblem
{
    /// <summary>Builds the response.</summary>
    /// <param name="actionContext">The action and what is wrong with its values.</param>
    /// <returns>400 with the fields, or with <see cref="FilyProblems.InvalidRequest"/> if no field is known.</returns>
    public static IActionResult Create(ActionContext actionContext)
    {
        // A body that cannot be read is reported under its parameter's name too, which the client does not know.
        var bodyParameters = actionContext.ActionDescriptor.Parameters.Where(p => p.BindingInfo?.BindingSource == BindingSource.Body).Select(p => p.Name).ToHashSet();
        var fieldProblems = actionContext.ModelState
            .Where(e => e.Value?.ValidationState == ModelValidationState.Invalid && !bodyParameters.Contains(e.Key))
            .Select(e => ToField(e.Key))
            .Where(f => f.Length > 0)
            .Select(f => new FieldProblem(f, FilyProblems.InvalidValue))
            .ToArray();
        var problemException = fieldProblems.Length > 0 ? new ProblemException(fieldProblems) : new ProblemException(FilyProblems.InvalidRequest);
        var problemDetails = ProblemResponse.Create(actionContext.HttpContext, problemException);
        return new ObjectResult(problemDetails) { StatusCode = problemDetails.Status, ContentTypes = { ProblemResponse.ContentType } };
    }

    // "$.name" (from the JSON reader) is already spelled as the client sent it; "Name" (from validation) is the C# property.
    private static string ToField(string key)
    {
        return key.StartsWith('$')
            ? key.TrimStart('$').TrimStart('.')
            : string.Join('.', key.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }
}
