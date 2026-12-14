using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Oidc;

/// <summary>Log messages of the OpenID Connect plug-in.</summary>
internal static partial class OidcLog
{
    /// <summary>Logs that a session could not be checked, so it stays valid for now.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="reason">What went wrong.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Could not check a session with the identity provider ({Reason}); it stays valid until the next check.")]
    public static partial void RevalidationFailed(ILogger logger, string reason);

    /// <summary>Logs that the identity provider ended a session.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="error">The identity provider's error description.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "The identity provider ended a session: {Error}.")]
    public static partial void SessionEnded(ILogger logger, string? error);

    /// <summary>Logs that a refresh token could not be revoked at sign-out.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="reason">What went wrong.</param>
    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Could not revoke the refresh token at sign-out ({Reason}).")]
    public static partial void RevocationFailed(ILogger logger, string reason);
}
