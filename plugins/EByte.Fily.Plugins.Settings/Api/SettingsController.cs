using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Settings.Api;

/// <summary>The HTTP API of the settings page, below <c>/api/settings</c>; administrators only.</summary>
[ApiController]
[Route("")]
public sealed class SettingsController : ControllerBase
{
    private readonly SettingsService _settingsService;

    /// <summary>Creates the controller.</summary>
    /// <param name="settingsService">Shows and saves the settings.</param>
    public SettingsController(SettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    /// <summary>Returns every setting the loaded plug-ins declare, with its value and where it comes from.</summary>
    /// <returns>The sections; 403 for people who are not administrators.</returns>
    [HttpGet("")]
    public ActionResult<IReadOnlyList<SettingsSectionResponse>> GetSettings()
    {
        if (!HttpContext.GetUserAccount().IsAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        return Ok(_settingsService.GetSections());
    }

    /// <summary>Saves new values for some settings of one section, all or none, for every pod.</summary>
    /// <param name="section">The configuration section, such as <c>Fily:S3Blobs</c>.</param>
    /// <param name="saveSettingsRequest">The new values.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 400 with the problems, each with the <c>keys</c> of its settings and a <c>message</c>; 403 for people who are not administrators.</returns>
    [HttpPut("{section}")]
    public async Task<IActionResult> SaveSettings(string section, SaveSettingsRequest saveSettingsRequest, CancellationToken cancellationToken)
    {
        var userAccount = HttpContext.GetUserAccount();
        if (!userAccount.IsAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        var problems = await _settingsService.SaveAsync(section, saveSettingsRequest.Values, userAccount, cancellationToken);
        return problems.Count > 0 ? BadRequest(problems) : NoContent();
    }
}
