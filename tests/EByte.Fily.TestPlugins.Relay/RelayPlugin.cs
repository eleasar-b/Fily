using EByte.Fily.TestPlugins.Relay;
using EByte.Fily.TestPlugins.Relay.Contracts;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("4b8f2d6e-91a3-4c57-b0e2-7d3a6f1c9e85", "EByte.Fily.Tests.Relay", DisplayName = "Relay, for tests")]

namespace EByte.Fily.TestPlugins.Relay;

/// <summary>Provides the <c>Test.Relay</c> role that its own contract defines.</summary>
public sealed class RelayPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IRelay, RelayService>();
    }
}
