using EByte.Fily.Contracts;
using EByte.Fily.Plugins.Settings;
using EByte.Fily.Plugins.Settings.Storage;
using EByte.Splicer;
using EByte.Splicer.AspNetCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("5d1f8b3e-7a24-4c69-9e0b-2f6a4c8d1e75", "EByte.Fily.Settings", DisplayName = "Settings")]
[assembly: FilyPlugin(Stage = PluginStage.Infrastructure)]
[assembly: SplicerWebPlugin(FrontendEntry = "index.js")]

namespace EByte.Fily.Plugins.Settings;

/// <summary>
/// Lets administrators change the settings plug-ins declare, through the HTTP API below
/// <c>/api/ebyte.fily.settings</c>. Keeps the saved values in its own data store, secrets
/// encrypted with Data Protection, and brings them to every pod over the event bus.
/// </summary>
public sealed class SettingsPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<SettingsStore>();
        services.AddSingleton<SettingsSync>();
        services.AddSingleton<IInfrastructureInitializer>(serviceProvider => serviceProvider.GetRequiredService<SettingsSync>());
        services.AddSingleton<SettingsService>();
    }
}
