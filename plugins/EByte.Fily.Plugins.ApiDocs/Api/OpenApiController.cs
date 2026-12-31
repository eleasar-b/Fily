using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.ApiDocs.Api;

/// <summary>Serves the OpenAPI document below <c>/api/ebyte.fily.apidocs</c>; administrators only.</summary>
[ApiController]
[Route("")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class OpenApiController : ControllerBase
{
    /// <summary>Returns the OpenAPI document of Fily's HTTP API with the plug-ins loaded now.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The document as OpenAPI 3.1 JSON; 403 for people who are not administrators.</returns>
    [HttpGet("openapi.json")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.Forbidden))]
    public async Task<IActionResult> GetDocument(CancellationToken cancellationToken)
    {
        if (!HttpContext.GetUserAccount().IsAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        return Content(await OpenApiDocumentBuilder.BuildAsync(HttpContext.RequestServices, cancellationToken), "application/json");
    }
}
