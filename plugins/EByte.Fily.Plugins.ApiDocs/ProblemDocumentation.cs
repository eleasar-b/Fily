using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace EByte.Fily.Plugins.ApiDocs;

/// <summary>Describes how requests fail: the shape of the answer and the codes each operation may answer with.</summary>
internal static class ProblemDocumentation
{
    private const string SchemaName = "FilyProblem";

    /// <summary>Adds the shape of a failed request's answer to the document.</summary>
    /// <param name="openApiDocument">The document.</param>
    public static void AddSchema(OpenApiDocument openApiDocument)
    {
        var fieldProblem = CreateObject(
            ("field", CreateString("The field of the request, in camel case.")),
            ("code", CreateString("The stable code of what is wrong with it.")),
            ("detail", CreateString("The English sentence for people.")),
            ("params", CreateParameters()));
        openApiDocument.AddComponent(SchemaName, CreateObject(
            ("type", CreateString("urn:fily:problem: and the code.")),
            ("status", new OpenApiSchema { Type = JsonSchemaType.Integer, Description = "The HTTP status code." }),
            ("code", CreateString("The stable code; act on this one.")),
            ("detail", CreateString("The English sentence for people.")),
            ("params", CreateParameters()),
            ("errors", new OpenApiSchema { Type = JsonSchemaType.Array, Items = fieldProblem, Description = "The wrong fields, if the request has any." }),
            ("traceId", CreateString("Finds the request in the log."))));
    }

    /// <summary>Adds the answer of a failed request, with a table of its codes, to an operation.</summary>
    /// <param name="openApiOperation">The operation.</param>
    /// <param name="openApiOperationTransformerContext">What the operation describes.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A completed task.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static Task AddResponse(OpenApiOperation openApiOperation, OpenApiOperationTransformerContext openApiOperationTransformerContext, CancellationToken cancellationToken)
    {
        var problemTypes = openApiOperationTransformerContext.Description.ActionDescriptor.EndpointMetadata
            .OfType<ProducesProblemsAttribute>()
            .Select(p => p.Problems)
            .Append(typeof(FilyProblems))
            .SelectMany(GetProblemTypes)
            .OrderBy(p => p.Status)
            .ThenBy(p => p.Code, StringComparer.Ordinal);
        openApiOperation.Responses ??= [];
        openApiOperation.Responses["default"] = new OpenApiResponse
        {
            Description = Describe(problemTypes),
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["application/problem+json"] = new OpenApiMediaType { Schema = new OpenApiSchemaReference(SchemaName, openApiOperationTransformerContext.Document) },
            },
        };
        return Task.CompletedTask;
    }

    private static IEnumerable<ProblemType> GetProblemTypes(Type problems)
    {
        return problems.GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => f.GetValue(null)).OfType<ProblemType>();
    }

    private static string Describe(IEnumerable<ProblemType> problemTypes)
    {
        var description = new StringBuilder("""
            The request failed. The codes of this part of the API and the general ones; not every operation uses all of them.

            A code about one field is in `errors`; `code` is then `fily.invalid-input`. The status can differ for `fily.invalid-request` and `fily.unexpected`.

            | Status | Code | Detail |
            | --- | --- | --- |

            """);
        foreach (var problemType in problemTypes)
        {
            description.Append(null, $"| {problemType.Status} | `{problemType.Code}` | {problemType.Detail.Replace("|", "\\|", StringComparison.Ordinal)} |\n");
        }

        return description.ToString();
    }

    private static OpenApiSchema CreateObject(params (string Name, IOpenApiSchema Schema)[] properties)
    {
        return new OpenApiSchema { Type = JsonSchemaType.Object, Properties = properties.ToDictionary(p => p.Name, p => p.Schema) };
    }

    private static OpenApiSchema CreateString(string description)
    {
        return new OpenApiSchema { Type = JsonSchemaType.String, Description = description };
    }

    private static OpenApiSchema CreateParameters()
    {
        return new OpenApiSchema { Type = JsonSchemaType.Object, Description = "The values of the placeholders in the sentence, by name.", AdditionalProperties = new OpenApiSchema() };
    }
}
