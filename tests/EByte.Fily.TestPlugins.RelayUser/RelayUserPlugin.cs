using EByte.Fily.TestPlugins.RelayUser;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("e2a95c17-6d40-4f8b-93c1-0b7e4d2a8f36", "EByte.Fily.Tests.RelayUser", DisplayName = "Relay user, for tests")]

namespace EByte.Fily.TestPlugins.RelayUser;

/// <summary>Needs the <c>Test.Relay</c> role, which another plug-in defines.</summary>
public sealed class RelayUserPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<RelayUser>();
    }
}
