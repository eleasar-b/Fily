using EByte.Fily.TestPlugins.SettingsProbe;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

[assembly: SplicerPlugin("2b7e4c19-8d3a-4f50-a6e2-9c1d5f7b3e84", "EByte.Fily.Tests.SettingsProbe", DisplayName = "Settings probe, for tests")]

namespace EByte.Fily.TestPlugins.SettingsProbe;

/// <summary>Declares settings and shows the values it sees, below <c>/api/ebyte.fily.tests.settingsprobe</c>.</summary>
public sealed class SettingsProbePlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddOptions<SettingsProbeOptions>().BindConfiguration(SettingsProbeOptions.Section);
        services.AddSingleton<StartValues>();
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        serviceProvider.GetRequiredService<StartValues>().StartGreeting = serviceProvider.GetRequiredService<IOptionsMonitor<SettingsProbeOptions>>().CurrentValue.StartGreeting;
    }
}
