namespace EByte.Fily.Host.DataProtection;

/// <summary>Log messages about the Data Protection keys.</summary>
internal static partial class DataProtectionLog
{
    /// <summary>Logs that Fily created a key encryption key file.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="path">The file.</param>
    [LoggerMessage(EventId = 20, Level = LogLevel.Warning, Message = "Created the key encryption key file {Path}. Back it up: without it, sessions and stored secrets cannot be read.")]
    public static partial void KeyEncryptionKeyGenerated(ILogger logger, string path);

    /// <summary>Logs that a Data Protection key was created under the current key encryption key.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="keyEncryptionKeyId">The id of the current key encryption key.</param>
    [LoggerMessage(EventId = 21, Level = LogLevel.Information, Message = "The default Data Protection key was not encrypted with the current key encryption key; created a new default key encrypted with {KeyEncryptionKeyId}.")]
    public static partial void KeyCreated(ILogger logger, string keyEncryptionKeyId);

    /// <summary>Logs that expired unencrypted keys were deleted.</summary>
    /// <param name="logger">The logger.</param>
    [LoggerMessage(EventId = 22, Level = LogLevel.Information, Message = "Deleted expired Data Protection keys that were stored unencrypted.")]
    public static partial void UnencryptedKeysDeleted(ILogger logger);

    /// <summary>Logs that the daily maintenance failed.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 23, Level = LogLevel.Warning, Message = "Maintaining the Data Protection keys failed; the next run tries again.")]
    public static partial void MaintenanceFailed(ILogger logger, Exception exception);
}
