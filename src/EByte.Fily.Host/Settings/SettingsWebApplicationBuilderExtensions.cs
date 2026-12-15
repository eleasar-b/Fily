using EByte.Fily.Contracts.Settings;
using Microsoft.Extensions.Configuration.EnvironmentVariables;

namespace EByte.Fily.Host.Settings;

/// <summary>Adds the settings page's layer to the host.</summary>
internal static class SettingsWebApplicationBuilderExtensions
{
    /// <summary>
    /// Puts the layer of the settings page into the configuration, above the settings files and below
    /// the environment variables and the command line, and registers <see cref="ISettingsLayer"/>.
    /// </summary>
    /// <param name="webApplicationBuilder">The host's builder.</param>
    public static void AddFilySettings(this WebApplicationBuilder webApplicationBuilder)
    {
        var settingsConfigurationProvider = new SettingsConfigurationProvider();
        var sources = webApplicationBuilder.Configuration.Sources;
        // The last unprefixed environment variables are the deployment's; ASPNETCORE_ and DOTNET_ ones come first.
        var environmentIndex = sources.Select((s, i) => (Source: s, Index: i))
            .LastOrDefault(s => s.Source is EnvironmentVariablesConfigurationSource { Prefix: null or "" }, (null!, sources.Count))
            .Index;
        sources.Insert(environmentIndex, new SettingsConfigurationSource(settingsConfigurationProvider));

        webApplicationBuilder.Services.AddSingleton(settingsConfigurationProvider);
        webApplicationBuilder.Services.AddSingleton<SettingsLayer>();
        webApplicationBuilder.Services.AddSingleton<ISettingsLayer>(serviceProvider => serviceProvider.GetRequiredService<SettingsLayer>());
    }
}
