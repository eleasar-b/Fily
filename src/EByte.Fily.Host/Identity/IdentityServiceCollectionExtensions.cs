using EByte.Fily.Contracts.DataProtection;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.DataProtection;
using EByte.Fily.Host.Roles;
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
    /// a sign-in provider plug-in (<see cref="ISignInProvider"/>) starts and ends sessions. The keys
    /// are encrypted with a key encryption key from the configuration before they are stored.
    /// </summary>
    /// <param name="services">The host's services.</param>
    public static void AddFilyIdentity(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("Fily");
        services.AddSingleton(serviceProvider => KeyEncryptionKeyRing.Load(serviceProvider.GetRequiredService<IConfiguration>()));
        services.AddOptions<KeyManagementOptions>().Configure<InfrastructureRoleLookup, KeyEncryptionKeyRing>((keyManagementOptions, infrastructureRoleLookup, keyEncryptionKeyRing) =>
        {
            // Every pod uses the same keys from the database plug-in's store, so each accepts every pod's cookies.
            keyManagementOptions.XmlRepository = (IDataProtectionKeyStore)infrastructureRoleLookup.Proxy(typeof(IDataProtectionKeyStore));
            keyManagementOptions.XmlEncryptor = new AesGcmXmlEncryptor(keyEncryptionKeyRing.Current);
        });
        // First of all hosted services: Data Protection's own one loads the key ring at start, and a ring
        // loaded before a new default key exists is only refreshed in the background.
        services.Insert(0, ServiceDescriptor.Singleton<IHostedService, DataProtectionKeyMaintenance>());

        services.AddAuthentication(authenticationOptions =>
            {
                authenticationOptions.DefaultScheme = ISignInProvider.SessionScheme;
                authenticationOptions.DefaultChallengeScheme = SignInProviderAuthenticationHandler.SchemeName;
                authenticationOptions.DefaultForbidScheme = SignInProviderAuthenticationHandler.SchemeName;
                authenticationOptions.AddScheme<SignInProviderAuthenticationHandler>(SignInProviderAuthenticationHandler.SchemeName, null);
            })
            .AddCookie(ISignInProvider.SessionScheme, cookieAuthenticationOptions =>
            {
                cookieAuthenticationOptions.Cookie.Name = "fily_session";
                cookieAuthenticationOptions.Cookie.SameSite = SameSiteMode.Lax;
                cookieAuthenticationOptions.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                cookieAuthenticationOptions.ExpireTimeSpan = SessionCleanup.IdleTimeout;
                cookieAuthenticationOptions.SlidingExpiration = true;
                cookieAuthenticationOptions.Events.OnSigningIn = SessionRevalidation.OnSigningIn;
                cookieAuthenticationOptions.Events.OnValidatePrincipal = SessionRevalidation.OnValidatePrincipal;
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
