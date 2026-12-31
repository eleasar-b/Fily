using EByte.Fily.Contracts.Identity;
using EByte.Fily.TestPlugins.SignInProbe;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;

[assembly: SplicerPlugin("9b2f4c71-6e38-4d05-a1c9-3f7e8d2b5a64", "EByte.Fily.Tests.SignInProbe", DisplayName = "Sign-in probe, for tests")]

namespace EByte.Fily.TestPlugins.SignInProbe;

/// <summary>A second plug-in that signs people in, so tests can check the guard that keeps at least one.</summary>
public sealed class SignInProbePlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISignInProvider, SignInProbeProvider>();
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
    }
}
