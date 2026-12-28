using EByte.Fily.Contracts.Mail;
using EByte.Fily.Contracts.Problems;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;
using MimeKit.Utils;

namespace EByte.Fily.Plugins.Smtp;

/// <summary>Sends mail through the configured SMTP server, with one connection per mail.</summary>
public sealed class SmtpMailSender : IMailSender
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private readonly IOptionsMonitor<SmtpOptions> _smtpOptionsMonitor;
    private readonly ILogger<SmtpMailSender> _logger;

    /// <summary>Creates the sender.</summary>
    /// <param name="smtpOptionsMonitor">The settings.</param>
    /// <param name="logger">Logs mail that could not be sent.</param>
    public SmtpMailSender(IOptionsMonitor<SmtpOptions> smtpOptionsMonitor, ILogger<SmtpMailSender> logger)
    {
        _smtpOptionsMonitor = smtpOptionsMonitor;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsReady => _smtpOptionsMonitor.CurrentValue.IsComplete();

    /// <inheritdoc />
    public async Task SendAsync(Mail mail, CancellationToken cancellationToken)
    {
        var smtpOptions = _smtpOptionsMonitor.CurrentValue;
        if (!smtpOptions.IsComplete())
        {
            throw new ProblemException(FilyProblems.MailNotReady);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            using var mimeMessage = CreateMessage(mail, smtpOptions);
            await SendAsync(mimeMessage, smtpOptions, timeout.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            SmtpLog.SendingFailed(_logger, ex, smtpOptions.Host, smtpOptions.Port);
            throw new ProblemException(FilyProblems.MailNotSent, new ProblemParameter("reason", DescribeFailure(ex)));
        }
    }

    private static MimeMessage CreateMessage(Mail mail, SmtpOptions smtpOptions)
    {
        var mimeMessage = new MimeMessage
        {
            Subject = mail.Subject,
            Body = new TextPart(TextFormat.Plain) { Text = mail.Text },
            // The default would tell the recipient the pod's name.
            MessageId = MimeUtils.GenerateMessageId(smtpOptions.SenderAddress.Split('@')[^1]),
        };
        mimeMessage.From.Add(new MailboxAddress(smtpOptions.SenderName, smtpOptions.SenderAddress));
        mimeMessage.To.Add(new MailboxAddress(mail.ToName, mail.ToAddress));
        // Keeps out-of-office replies away (RFC 3834).
        mimeMessage.Headers.Add(HeaderId.AutoSubmitted, "auto-generated");
        return mimeMessage;
    }

    private static async Task SendAsync(MimeMessage mimeMessage, SmtpOptions smtpOptions, CancellationToken cancellationToken)
    {
        using var smtpClient = new SmtpClient();
        // As HttpClient does by default: a cluster that cannot reach the certificate authority could send nothing otherwise.
        smtpClient.CheckCertificateRevocation = false;
        var secureSocketOptions = smtpOptions.Encryption switch
        {
            SmtpEncryption.None => SecureSocketOptions.None,
            SmtpEncryption.Tls => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.StartTls,
        };
        await smtpClient.ConnectAsync(smtpOptions.Host, smtpOptions.Port, secureSocketOptions, cancellationToken);
        if (smtpOptions.RequiresSignIn)
        {
            await smtpClient.AuthenticateAsync(smtpOptions.UserName, smtpOptions.Password, cancellationToken);
        }

        // No DisconnectAsync: the server has accepted the mail, so a failing goodbye must not look like a failure.
        await smtpClient.SendAsync(new SmtpSendRequest(mimeMessage), cancellationToken);
    }

    private static string DescribeFailure(Exception exception)
    {
        return exception switch
        {
            OperationCanceledException => "The mail server did not answer in time.",
            // Its own message is several paragraphs for developers.
            SslHandshakeException => "No secure connection to the mail server. Check the port, the encryption and the server’s certificate.",
            _ => exception.Message,
        };
    }
}
