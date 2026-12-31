using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Mail;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Contracts.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Smtp.Api;

/// <summary>The HTTP API of the SMTP plug-in, below <c>/api/ebyte.fily.mail.smtp</c>; administrators only.</summary>
[ApiController]
[Route("mail")]
public sealed class MailController : ControllerBase
{
    private readonly IMailSender _mailSender;

    /// <summary>Creates the controller.</summary>
    /// <param name="mailSender">Sends the mail.</param>
    public MailController(IMailSender mailSender)
    {
        _mailSender = mailSender;
    }

    /// <summary>Sends a test mail to the administrator who asks for it, with the saved settings.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The text for the settings page when the mail server has accepted the mail; 502 with its reason if it has not.</returns>
    [HttpPost("test")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.Forbidden), nameof(FilyProblems.MailNotReady), nameof(FilyProblems.MailNotSent))]
    [ProducesProblems(typeof(SmtpProblems), nameof(SmtpProblems.NoEmailAddress))]
    public async Task<SettingsActionResponse> SendTestMail(CancellationToken cancellationToken)
    {
        var userAccount = HttpContext.GetUserAccount();
        if (!userAccount.IsAdmin)
        {
            throw new ProblemException(FilyProblems.Forbidden);
        }

        if (string.IsNullOrEmpty(userAccount.Email))
        {
            throw new ProblemException(SmtpProblems.NoEmailAddress);
        }

        await _mailSender.SendAsync(new Mail(userAccount.Email, userAccount.Name, "Test mail from Fily", "This is a test mail from Fily. Sending mail works."), cancellationToken);
        return new SettingsActionResponse($"Test mail sent to {userAccount.Email}");
    }
}
