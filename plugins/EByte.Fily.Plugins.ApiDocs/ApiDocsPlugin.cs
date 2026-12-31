using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("9be62b07-3344-4fb6-b1c4-17fb5f315d81", "EByte.Fily.ApiDocs", DisplayName = "API documentation")]
[assembly: SplicerWebPlugin(FrontendEntry = "index.js")]

namespace EByte.Fily.Plugins.ApiDocs;

/// <summary>
/// Describes the HTTP API of Fily and of the plug-ins loaded now as an OpenAPI document at
/// <c>/api/ebyte.fily.apidocs/openapi.json</c>, and shows it in Swagger UI below Administration. Administrators
/// only. The document is built anew for each request, so plug-ins loaded or unloaded since show up or
/// go away, and it keeps nothing of them.
/// </summary>
public sealed class ApiDocsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        // The controller is all; it builds what it needs per request.
    }
}
