using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Hosting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace EByte.Fily.Host.Identity;

/// <summary>Registers sign-in, the session cookie and the shared Data Protection keys.</summary>
internal static class IdentityServiceCollectionExtensions
{
    /// <summary>
    /// Every endpoint needs a signed-in person unless it allows anonymous access. The session lives
    /// in a cookie protected with Data Protection keys from a plug-in's store, so any pod accepts it;
    /// a sign-in provider plug-in (<see cref="ISignInProvider"/>) starts and ends sessions.
    /// </summary>
    /// <param name="services">The host's services.</param>
    public static void AddFilyIdentity(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("Fily");
        services.AddOptions<KeyManagementOptions>().Configure<FilyStores>((keyManagementOptions, filyStores) =>
        {
            keyManagementOptions.XmlRepository = new PluginXmlRepository(filyStores);
        });

        services.AddAuthentication(authenticationOptions =>
            {
                authenticationOptions.DefaultScheme = IdentityDefaults.SessionScheme;
                authenticationOptions.DefaultChallengeScheme = SignInProviderAuthenticationHandler.SchemeName;
                authenticationOptions.DefaultForbidScheme = SignInProviderAuthenticationHandler.SchemeName;
                authenticationOptions.AddScheme<SignInProviderAuthenticationHandler>(SignInProviderAuthenticationHandler.SchemeName, null);
            })
            .AddCookie(IdentityDefaults.SessionScheme, cookieAuthenticationOptions =>
            {
                cookieAuthenticationOptions.Cookie.Name = "fily_session";
                cookieAuthenticationOptions.Cookie.SameSite = SameSiteMode.Lax;
                cookieAuthenticationOptions.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                cookieAuthenticationOptions.ExpireTimeSpan = TimeSpan.FromHours(8);
                cookieAuthenticationOptions.SlidingExpiration = true;
                cookieAuthenticationOptions.Events.OnSigningIn = SessionRevalidation.OnSigningIn;
                cookieAuthenticationOptions.Events.OnValidatePrincipal = SessionRevalidation.OnValidatePrincipal;
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
