using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Settings;

/// <summary>Log messages of the settings plug-in.</summary>
internal static partial class SettingsLog
{
    /// <summary>Logs that a saved secret cannot be decrypted, such as after its Data Protection key was lost.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="key">The setting's configuration key.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "The saved secret {Key} cannot be decrypted and is ignored; save it again on the settings page.")]
    public static partial void SecretUnreadable(ILogger logger, Exception exception, string key);
}
