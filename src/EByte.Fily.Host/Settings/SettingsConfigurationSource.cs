namespace EByte.Fily.Host.Settings;

/// <summary>Adds the one <see cref="SettingsConfigurationProvider"/> to the configuration, however often it is built.</summary>
/// <param name="settingsConfigurationProvider">The provider the host keeps.</param>
internal sealed class SettingsConfigurationSource(SettingsConfigurationProvider settingsConfigurationProvider) : IConfigurationSource
{
    /// <inheritdoc />
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return settingsConfigurationProvider;
    }
}
