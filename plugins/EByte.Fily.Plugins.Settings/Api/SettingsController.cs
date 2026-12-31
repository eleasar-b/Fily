using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Problems;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Settings.Api;

/// <summary>The HTTP API of the settings page, below <c>/api/ebyte.fily.settings</c>; administrators only.</summary>
[ApiController]
[Route("")]
[ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.Forbidden))]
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
            throw new ProblemException(FilyProblems.Forbidden);
        }

        return Ok(_settingsService.GetSections());
    }

    /// <summary>Saves new values for some settings of one section, all or none, for every pod.</summary>
    /// <param name="section">The configuration section, such as <c>Fily:S3Blobs</c>.</param>
    /// <param name="saveSettingsRequest">The new values.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 400 with an entry in <c>errors</c> for each setting that is wrong, its key as the <c>field</c>; 403 for people who are not administrators.</returns>
    [HttpPut("{section}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound), nameof(FilyProblems.Conflict))]
    [ProducesProblems(typeof(SettingsProblems), nameof(SettingsProblems.UnknownSetting), nameof(SettingsProblems.DeploymentOnly), nameof(SettingsProblems.Locked))]
    public async Task<IActionResult> SaveSettings(string section, SaveSettingsRequest saveSettingsRequest, CancellationToken cancellationToken)
    {
        var userAccount = HttpContext.GetUserAccount();
        if (!userAccount.IsAdmin)
        {
            throw new ProblemException(FilyProblems.Forbidden);
        }

        await _settingsService.SaveAsync(section, saveSettingsRequest.Values, userAccount, cancellationToken);
        return NoContent();
    }
}
