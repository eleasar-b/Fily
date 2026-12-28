using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace EByte.Fily.Plugins.ApiDocs;

/// <summary>
/// Builds the OpenAPI document of the application's endpoints with ASP.NET Core's OpenAPI generator.
/// </summary>
/// <remarks>
/// The generator and ApiExplorer remember the types they describe, which would keep an unloaded plug-in
/// in memory. So each document gets its own short-lived container with a generator and an ApiExplorer
/// collection that are thrown away afterwards; only the host's description providers, which keep nothing,
/// are reused.
/// </remarks>
internal static class OpenApiDocumentBuilder
{
    private const string DocumentName = "fily";

    /// <summary>Builds the document of every endpoint the application has now.</summary>
    /// <param name="hostServiceProvider">The services of the request, which reach the host's.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The document as OpenAPI 3.1 JSON.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static async Task<string> BuildAsync(IServiceProvider hostServiceProvider, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var hostEnvironment = hostServiceProvider.GetRequiredService<IHostEnvironment>();
        services.AddSingleton(hostEnvironment);
        services.AddSingleton(hostServiceProvider.GetRequiredService<IOptions<JsonOptions>>());
        services.AddSingleton<IApiDescriptionGroupCollectionProvider>(new ApiDescriptionGroupCollectionProvider(
            hostServiceProvider.GetRequiredService<IActionDescriptorCollectionProvider>(),
            hostServiceProvider.GetServices<IApiDescriptionProvider>()));
        services.AddOpenApi(DocumentName, openApiOptions => openApiOptions
            .AddDocumentTransformer((openApiDocument, _, _) => TransformDocument(openApiDocument))
            .AddOperationTransformer(ProblemDocumentation.AddResponse));

        await using var serviceProvider = services.BuildServiceProvider();
        var openApiDocumentProvider = serviceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>(DocumentName);
        var openApiDocument = await openApiDocumentProvider.GetOpenApiDocumentAsync(cancellationToken);
        return await openApiDocument.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1, cancellationToken);
    }

    private static Task TransformDocument(OpenApiDocument openApiDocument)
    {
        openApiDocument.Info.Title = "Fily API";
        openApiDocument.Info.Description = "The HTTP API of this Fily installation. Requests run as the signed-in person. Uploads use the tus protocol (tus.io) at /api/uploads, which this document does not describe.";
        ProblemDocumentation.AddSchema(openApiDocument);
        return Task.CompletedTask;
    }
}
