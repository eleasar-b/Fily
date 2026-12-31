using EByte.Fily.Contracts.Problems;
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

    /// <summary>Fails with an error the plug-in declares.</summary>
    /// <returns>Nothing.</returns>
    /// <exception cref="ProblemException">Always.</exception>
    [HttpGet("problem")]
    [ProducesProblems(typeof(SettingsProbeProblems), nameof(SettingsProbeProblems.LimitReached))]
    public IActionResult FailExpectedly()
    {
        throw new ProblemException(SettingsProbeProblems.LimitReached, new ProblemParameter("name", "The {limit} probe"), new ProblemParameter("limit", _optionsMonitor.CurrentValue.Limit));
    }

    /// <summary>Fails with errors the action does not declare.</summary>
    /// <returns>Nothing.</returns>
    /// <exception cref="ProblemException">Always.</exception>
    [HttpGet("undeclared")]
    public IActionResult FailUndeclared()
    {
        throw new ProblemException(new FieldProblem("limit", SettingsProbeProblems.LimitReached, new ProblemParameter("name", "The probe"), new ProblemParameter("limit", _optionsMonitor.CurrentValue.Limit)));
    }

    /// <summary>Fails with a bug.</summary>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [HttpGet("bug")]
    public IActionResult FailUnexpectedly()
    {
        throw new ArgumentException($"An internal detail: {_startValues.StartGreeting}.");
    }

    /// <summary>Reads values and does nothing with them.</summary>
    /// <param name="settingsProbeRequest">The values.</param>
    /// <returns>No content.</returns>
    [HttpPost("")]
    public IActionResult Post(SettingsProbeRequest settingsProbeRequest)
    {
        return NoContent();
    }
}
