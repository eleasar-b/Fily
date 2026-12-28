using EByte.Fily.Contracts.Problems;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Hosting;

/// <summary>Tells the web UI shell which plug-in frontends to load.</summary>
/// <param name="pluginHost">The plug-in host.</param>
[ApiController]
// One section for the host in the API documentation, next to one per plug-in controller.
[Tags("Fily")]
internal sealed class ShellController(PluginHost pluginHost) : ControllerBase
{
    /// <summary>Returns the frontend entry modules of the loaded plug-ins.</summary>
    /// <returns>One entry per plug-in with a frontend.</returns>
    [HttpGet("/api/shell/apps")]
    public IEnumerable<ShellApp> GetApps()
    {
        return pluginHost.Plugins
            .Where(p => p.FrontendEntry is not null)
            .Select(p => new ShellApp(p.Key, p.DisplayName, $"/apps/{p.Key.ToLowerInvariant()}/{p.FrontendEntry}"))
            .ToList();
    }

    /// <summary>Keeps unknown API paths at 404 instead of answering with the shell's page.</summary>
    /// <returns>404.</returns>
    [Route("/api/{**path}")]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public IActionResult UnknownApi()
    {
        return NotFound();
    }
}
