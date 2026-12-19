using System.Globalization;
using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace EByte.Fily.Host.Identity;

/// <summary>
/// Checks a session with the identity provider every <see cref="Interval"/> while it is used. The
/// cookie renews itself while it is used, so without this check a person whose access was revoked
/// at the identity provider would keep it as long as they keep using Fily.
/// </summary>
internal static class SessionRevalidation
{
    /// <summary>How long a session is used before a request checks it again.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    /// <summary>
    /// How old the last check must be for the shell's heartbeat to check again: shorter than
    /// <see cref="Interval"/>, so while the web UI is open the heartbeat checks first and no request
    /// the person waits for does.
    /// </summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromMinutes(10);

    /// <summary>The path of the shell's heartbeat.</summary>
    public const string HeartbeatPath = "/api/session/heartbeat";

    private const string CheckedKey = "fily.checked";

    private const string SignedInKey = "fily.signed_in";

    /// <summary>
    /// Notes the time of sign-in, also as the last check, and which sign-in plug-in started the session.
    /// Renewing the cookie does not sign in again, so the time stays that of the sign-in.
    /// </summary>
    /// <param name="cookieSigningInContext">The sign-in.</param>
    /// <returns>A completed task.</returns>
    public static Task OnSigningIn(CookieSigningInContext cookieSigningInContext)
    {
        var now = Now(cookieSigningInContext.HttpContext).ToString("O", CultureInfo.InvariantCulture);
        cookieSigningInContext.Properties.Items[CheckedKey] = now;
        cookieSigningInContext.Properties.Items[SignedInKey] = now;

        // shortcut: the one sign-in provider started the session; with a sign-in picker the picked one does.
        var signInProvider = cookieSigningInContext.HttpContext.RequestServices.GetRequiredService<FilyStores>().FindSignInProvider();
        if (signInProvider is not null && cookieSigningInContext.Principal?.Identity is ClaimsIdentity claimsIdentity)
        {
            foreach (var claim in claimsIdentity.FindAll(IdentityDefaults.SignInPluginClaim).ToList())
            {
                claimsIdentity.RemoveClaim(claim);
            }

            claimsIdentity.AddClaim(new Claim(IdentityDefaults.SignInPluginClaim, FilyStores.SignInPluginKeyOf(signInProvider)));
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Asks the sign-in provider about a session whose last check is older than <see cref="Interval"/>,
    /// and ends it if the identity provider has ended it.
    /// </summary>
    /// <param name="cookieValidatePrincipalContext">The session to check.</param>
    /// <returns>A task that completes when the session is checked.</returns>
    public static async Task OnValidatePrincipal(CookieValidatePrincipalContext cookieValidatePrincipalContext)
    {
        var httpContext = cookieValidatePrincipalContext.HttpContext;
        var now = Now(httpContext);
        var lastChecked = cookieValidatePrincipalContext.Properties.Items.TryGetValue(CheckedKey, out var value)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
                ? parsed
                : DateTimeOffset.MinValue;
        var interval = httpContext.Request.Path == HeartbeatPath ? HeartbeatInterval : Interval;
        if (now - lastChecked < interval)
        {
            return;
        }

        // Without a provider nobody can sign in either; keep the session rather than end every one.
        var signInProvider = httpContext.RequestServices.GetRequiredService<FilyStores>().FindSignInProvider();
        if (signInProvider is not null && !await signInProvider.RevalidateAsync(httpContext, cookieValidatePrincipalContext.Properties))
        {
            cookieValidatePrincipalContext.RejectPrincipal();
            await httpContext.SignOutAsync(cookieValidatePrincipalContext.Scheme.Name);
            return;
        }

        cookieValidatePrincipalContext.Properties.Items[CheckedKey] = now.ToString("O", CultureInfo.InvariantCulture);
        cookieValidatePrincipalContext.ShouldRenew = true;
    }

    /// <summary>Gets when a session started, as <see cref="OnSigningIn"/> noted it.</summary>
    /// <param name="authenticationProperties">The session's properties, if there is a session cookie.</param>
    /// <returns>The time of sign-in, or <see langword="null"/> for a session without one.</returns>
    public static DateTimeOffset? GetSignedIn(AuthenticationProperties? authenticationProperties)
    {
        return authenticationProperties?.Items.TryGetValue(SignedInKey, out var value) == true
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var signedIn)
                ? signedIn
                : null;
    }

    private static DateTimeOffset Now(HttpContext httpContext)
    {
        return httpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
    }
}
