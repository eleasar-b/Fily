namespace EByte.Fily.Host.Search;

/// <summary>Log messages about the search.</summary>
internal static partial class SearchLog
{
    /// <summary>Logs that a search provider failed; the others' results are still returned.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="providerType">The provider's type name.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 30, Level = LogLevel.Warning, Message = "The search provider {ProviderType} failed; its results are left out.")]
    public static partial void ProviderFailed(ILogger logger, string providerType, Exception exception);
}
