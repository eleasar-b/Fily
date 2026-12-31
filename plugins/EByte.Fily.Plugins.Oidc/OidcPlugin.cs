using EByte.Fily.Contracts.Identity;
using EByte.Fily.Plugins.Oidc;
using EByte.Splicer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

[assembly: SplicerPlugin("5c1d8e2a-7f4b-4a93-8e60-2b9d4f1a7c35", "EByte.Fily.SignIn.Oidc", DisplayName = "OpenID Connect sign-in")]

namespace EByte.Fily.Plugins.Oidc;

/// <summary>Signs people in with an OpenID Connect identity provider, such as Keycloak, Entra ID or Authentik.</summary>
public sealed class OidcPlugin : IPlugin
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddOptions<OpenIdConnectOptions>(OidcSignInProvider.SchemeName).Configure<Microsoft.Extensions.Configuration.IConfiguration>(OidcOptionsSetup.Configure);
        services.AddSingleton<IPostConfigureOptions<OpenIdConnectOptions>, OpenIdConnectPostConfigureOptions>();
        services.AddSingleton<ISignInProvider, OidcSignInProvider>();
    }

    /// <inheritdoc />
    public void OnStarted(IServiceProvider serviceProvider)
    {
        // A missing authority or client id stops the pod at start, not at the first sign-in.
        serviceProvider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OidcSignInProvider.SchemeName).Validate(OidcSignInProvider.SchemeName);
    }
}
