using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.Smtp;

/// <summary>The plug-in's settings, below <c>Fily:Smtp</c>. Every mail reads them anew, so a change needs no reload.</summary>
[Settings(Section, Title = "Mail")]
[SettingsAction("Send test mail", "/api/ebyte.fily.mail.smtp/mail/test")]
public sealed class SmtpOptions : IValidatableObject
{
    /// <summary>The configuration section of the plug-in.</summary>
    public const string Section = "Fily:Smtp";

    /// <summary>Gets or sets the mail server's host name; empty switches mail off.</summary>
    [Setting("SMTP server", Description = "Host name of the mail server, such as smtp.example.com. Without one, Fily sends no mail.")]
    public string Host { get; set; } = "";

    /// <summary>Gets or sets the mail server's port.</summary>
    [Setting("Port", Description = "Usually 587 for StartTls and 465 for Tls.")]
    public int Port { get; set; } = 587;

    /// <summary>Gets or sets how the connection is encrypted.</summary>
    [Setting("Encryption", Description = "StartTls switches to TLS after connecting, Tls uses it from the start. None sends mail and password readable over the network.")]
    public SmtpEncryption Encryption { get; set; } = SmtpEncryption.StartTls;

    /// <summary>Gets or sets a value indicating whether a server certificate must be known not to be revoked.</summary>
    [Setting("Check for revoked certificates", Description = "Refuses the mail server if its certificate is revoked, or if the certificate authority cannot be asked. Turn off only if your certificate authority publishes no revocation list.")]
    public bool CheckCertificateRevocation { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the server wants a user name and password.</summary>
    [Setting("Server requires sign-in")]
    public bool RequiresSignIn { get; set; }

    /// <summary>Gets or sets the user name at the mail server.</summary>
    [Setting("User name")]
    [VisibleWhen(nameof(RequiresSignIn), true)]
    public string UserName { get; set; } = "";

    /// <summary>Gets or sets the password at the mail server.</summary>
    [Setting("Password")]
    [VisibleWhen(nameof(RequiresSignIn), true)]
    [Secret]
    public string Password { get; set; } = "";

    /// <summary>Gets or sets the address mail comes from.</summary>
    [Setting("Sender address", Description = "Address that mail from Fily comes from, such as fily@example.com.")]
    public string SenderAddress { get; set; } = "";

    /// <summary>Gets or sets the name mail comes from.</summary>
    [Setting("Sender name")]
    public string SenderName { get; set; } = "Fily";

    /// <summary>Returns whether the settings are enough to send mail.</summary>
    /// <returns><see langword="true"/> if there is a server and nothing it needs is missing.</returns>
    public bool IsComplete()
    {
        return !string.IsNullOrWhiteSpace(Host) && !Validate(new ValidationContext(this)).Any();
    }

    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Without a server nothing is sent, so an emptied server field can always be saved.
        if (string.IsNullOrWhiteSpace(Host))
        {
            yield break;
        }

        // The mail library cannot connect to an IPv6 address in brackets.
        if (Uri.CheckHostName(Host) == UriHostNameType.Unknown || Host.StartsWith('['))
        {
            yield return new ValidationResult("Enter only a host name or IP address, such as smtp.example.com. The port has its own field.", [nameof(Host)]);
        }

        // Not [Range]: values of the deployment are only checked here.
        if (Port is < 1 or > 65535)
        {
            yield return new ValidationResult("Enter a port from 1 to 65535.", [nameof(Port)]);
        }

        if (!MailAddress.TryCreate(SenderAddress, out var mailAddress) || mailAddress.Address != SenderAddress)
        {
            yield return new ValidationResult("Enter an email address, such as fily@example.com.", [nameof(SenderAddress)]);
        }

        if (RequiresSignIn && string.IsNullOrEmpty(UserName))
        {
            yield return new ValidationResult("Enter the user name.", [nameof(UserName)]);
        }

        if (RequiresSignIn && string.IsNullOrEmpty(Password))
        {
            yield return new ValidationResult("Enter the password.", [nameof(Password)]);
        }
    }
}
