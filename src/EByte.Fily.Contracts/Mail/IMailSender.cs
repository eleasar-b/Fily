using EByte.Fily.Contracts.Problems;
using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Mail;

/// <summary>
/// Sends a mail to one address, such as a link to reset a password. To tell people that something happened,
/// use <see cref="Notifications.INotifier"/> instead: a mail sent here shows up nowhere in Fily. If several
/// plug-ins provide it, the host uses the first one.
/// </summary>
[FilyRole("Fily.MailSender", "Mail sender", RoleCardinality.Any, Description = "Sends mail, such as links to reset a password.")]
public interface IMailSender
{
    /// <summary>
    /// Gets a value indicating whether mail can be sent, that is, whether the settings are complete. It says
    /// nothing about whether the mail server can be reached.
    /// </summary>
    bool IsReady { get; }

    /// <summary>Hands a mail to the mail server and waits for its answer, up to 30 seconds. It does not try again.</summary>
    /// <param name="mail">The mail.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    /// <returns>A task that completes when the mail server has accepted the mail.</returns>
    /// <exception cref="ProblemException">
    /// <see cref="FilyProblems.MailNotReady"/>, or <see cref="FilyProblems.MailNotSent"/> with the reason, which
    /// may name the mail server: show it to administrators only.
    /// </exception>
    Task SendAsync(Mail mail, CancellationToken cancellationToken);
}
