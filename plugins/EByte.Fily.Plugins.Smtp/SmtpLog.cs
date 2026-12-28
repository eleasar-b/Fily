using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Smtp;

/// <summary>Log messages of the SMTP plug-in.</summary>
internal static partial class SmtpLog
{
    /// <summary>Logs that a mail could not be sent.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="host">The mail server.</param>
    /// <param name="port">Its port.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Sending a mail through {Host}:{Port} failed.")]
    public static partial void SendingFailed(ILogger logger, Exception exception, string host, int port);

    /// <summary>Logs at start that a setting is wrong, so no mail can be sent.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="key">The setting's configuration key.</param>
    /// <param name="problem">What is wrong with it.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Mail cannot be sent, because {Key} is not valid: {Problem}")]
    public static partial void InvalidSetting(ILogger logger, string key, string? problem);
}
