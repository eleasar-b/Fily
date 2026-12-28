namespace EByte.Fily.Plugins.Smtp;

/// <summary>How the connection to the mail server is encrypted.</summary>
public enum SmtpEncryption
{
    /// <summary>Starts in plain text and switches to TLS before anything else, usually on port 587. Fails if the server cannot.</summary>
    StartTls,

    /// <summary>TLS from the start, usually on port 465.</summary>
    Tls,

    /// <summary>No encryption, only for a server on the same private network.</summary>
    None,
}
