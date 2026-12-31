using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace EByte.Fily.Plugins.Oidc;

/// <summary>Turns the plug-in's configuration into the options of the OpenID Connect handler.</summary>
internal static class OidcOptionsSetup
{
    /// <summary>Configures the handler: authorization code flow with PKCE, signing in to the host's session.</summary>
    /// <param name="openIdConnectOptions">The options to set.</param>
    /// <param name="configuration">The application's configuration.</param>
    public static void Configure(OpenIdConnectOptions openIdConnectOptions, IConfiguration configuration)
    {
        var oidcOptions = configuration.GetSection(OidcOptions.Section).Get<OidcOptions>() ?? new OidcOptions();
        openIdConnectOptions.Authority = oidcOptions.Authority;
        openIdConnectOptions.ClientId = oidcOptions.ClientId;
        openIdConnectOptions.ClientSecret = oidcOptions.ClientSecret;
        openIdConnectOptions.RequireHttpsMetadata = oidcOptions.RequireHttpsMetadata;
        openIdConnectOptions.BackchannelHttpHandler = new HttpClientHandler { CheckCertificateRevocationList = oidcOptions.CheckCertificateRevocation };
        openIdConnectOptions.SignInScheme = ISignInProvider.SessionScheme;
        openIdConnectOptions.SignOutScheme = ISignInProvider.SessionScheme;
        openIdConnectOptions.ResponseType = "code";
        openIdConnectOptions.Scope.Add("email");

        // A refresh token that is not bound to the identity provider's browser session, so its idle
        // and maximum times (30 minutes and 10 hours in Keycloak) do not end Fily sessions or long
        // uploads; disabling the person still makes the next check fail.
        openIdConnectOptions.Scope.Add("offline_access");

        // A session check runs inside a request: a hanging identity provider must not hold it long.
        openIdConnectOptions.BackchannelTimeout = TimeSpan.FromSeconds(10);
        openIdConnectOptions.MapInboundClaims = false;
        openIdConnectOptions.TokenValidationParameters.NameClaimType = FilyClaimTypes.Name;
        openIdConnectOptions.GetClaimsFromUserInfoEndpoint = true;

        // Fily gives access to groups and makes members of the admin group administrators; some
        // identity providers send the groups only from the userinfo endpoint.
        openIdConnectOptions.ClaimActions.MapJsonKey(FilyClaimTypes.Groups, "groups");

        // The code comes back in the query of a top-level GET, so SameSite=Lax cookies are enough and
        // plain HTTP works in development; form_post would need SameSite=None, which needs HTTPS.
        openIdConnectOptions.ResponseMode = "query";
        openIdConnectOptions.CorrelationCookie.SameSite = SameSiteMode.Lax;
        openIdConnectOptions.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        openIdConnectOptions.NonceCookie.SameSite = SameSiteMode.Lax;
        openIdConnectOptions.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        // Keep the id token, which sign-out sends to the identity provider, and the refresh token,
        // which checks the session; not the access token, which Fily does not use: a smaller cookie.
        openIdConnectOptions.SaveTokens = true;
        openIdConnectOptions.Events.OnTicketReceived = OnTicketReceived;
        openIdConnectOptions.Events.OnRemoteFailure = OnRemoteFailure;
    }

    private static Task OnTicketReceived(TicketReceivedContext ticketReceivedContext)
    {
        ticketReceivedContext.Properties?.StoreTokens(ticketReceivedContext.Properties.GetTokens().Where(t => t.Name is "id_token" or "refresh_token").ToList());

        // The session's claims follow FilyClaimTypes; OpenID Connect's "sub", "email" and "groups" already do.
        if (ticketReceivedContext.Principal?.Identity is ClaimsIdentity claimsIdentity
            && claimsIdentity.FindFirst(FilyClaimTypes.Name) is null
            && claimsIdentity.FindFirst("preferred_username") is { } preferredUsername)
        {
            claimsIdentity.AddClaim(new Claim(FilyClaimTypes.Name, preferredUsername.Value));
        }

        return Task.CompletedTask;
    }

    private static Task OnRemoteFailure(RemoteFailureContext remoteFailureContext)
    {
        // For example when the person cancels at the identity provider; details are logged by the handler.
        remoteFailureContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
        remoteFailureContext.HandleResponse();
        return remoteFailureContext.Response.WriteAsync("Sign-in failed. Reload Fily to try again.");
    }
}
