using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace EByte.Fily.TestPlugins.SettingsProbe;

/// <summary>Shows the values the plug-in sees.</summary>
[ApiController]
[Route("")]
public sealed class SettingsProbeController : ControllerBase
{
    private readonly IOptionsMonitor<SettingsProbeOptions> _optionsMonitor;
    private readonly StartValues _startValues;

    /// <summary>Creates the controller.</summary>
    /// <param name="optionsMonitor">The live settings.</param>
    /// <param name="startValues">The values read at start.</param>
    public SettingsProbeController(IOptionsMonitor<SettingsProbeOptions> optionsMonitor, StartValues startValues)
    {
        _optionsMonitor = optionsMonitor;
        _startValues = startValues;
    }

    /// <summary>Returns the current values, with the start greeting as read at start.</summary>
    /// <returns>The values.</returns>
    [HttpGet("")]
    public SettingsProbeOptions Get()
    {
        var current = _optionsMonitor.CurrentValue;
        return new SettingsProbeOptions
        {
            Greeting = current.Greeting,
            StartGreeting = _startValues.StartGreeting ?? "",
            ApiKey = current.ApiKey,
            Limit = current.Limit,
            Endpoint = current.Endpoint,
            Locked = current.Locked,
        };
    }
}
