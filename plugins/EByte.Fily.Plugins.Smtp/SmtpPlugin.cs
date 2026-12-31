using System.ComponentModel.DataAnnotations;
using EByte.Fily.Contracts.Mail;
using EByte.Fily.Plugins.Smtp;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

[assembly: SplicerPlugin("d3a7c1e5-62b8-4f09-9d4e-7b1f5a8c2e36", "EByte.Fily.Mail.Smtp", DisplayName = "SMTP email")]

namespace EByte.Fily.Plugins.Smtp;

/// <summary>Sends mail through an SMTP server, and a test mail with <c>POST /api/ebyte.fily.mail.smtp/mail/test</c>.</summary>
public sealed class SmtpPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddOptions<SmtpOptions>().BindConfiguration(SmtpOptions.Section);
        services.AddSingleton<IMailSender, SmtpMailSender>();
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        // A value of the deployment that cannot be read, such as a port that is no number, fails here and not with the first mail.
        var smtpOptions = serviceProvider.GetRequiredService<IOptionsMonitor<SmtpOptions>>().CurrentValue;
        var logger = serviceProvider.GetRequiredService<ILogger<SmtpPlugin>>();
        foreach (var validationResult in smtpOptions.Validate(new ValidationContext(smtpOptions)))
        {
            SmtpLog.InvalidSetting(logger, SmtpOptions.Section + ":" + validationResult.MemberNames.First(), validationResult.ErrorMessage);
        }
    }
}
