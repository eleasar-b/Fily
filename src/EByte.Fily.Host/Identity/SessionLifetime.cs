using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace EByte.Fily.Host.Identity;

/// <summary>
/// Ends every session a fixed time after sign-in, however active it is. The cookie renews itself
/// while it is used, and Fily does not ask the identity provider again, so without this limit a
/// person whose access was revoked there would keep it as long as they keep using Fily.
/// </summary>
internal static class SessionLifetime
{
    /// <summary>How long a session lasts at most after sign-in.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    // Not IssuedUtc: every renewal of the cookie resets it.
    private const string SignedInKey = "fily.signedIn";

    /// <summary>Notes the time of sign-in in the session.</summary>
    /// <param name="cookieSigningInContext">The sign-in.</param>
    /// <returns>A completed task.</returns>
    public static Task OnSigningIn(CookieSigningInContext cookieSigningInContext)
    {
        var timeProvider = cookieSigningInContext.HttpContext.RequestServices.GetRequiredService<TimeProvider>();
        cookieSigningInContext.Properties.Items[SignedInKey] = timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
        return Task.CompletedTask;
    }

    /// <summary>Rejects a session that is older than <see cref="MaxAge"/>, or that has no time of sign-in.</summary>
    /// <param name="cookieValidatePrincipalContext">The session to check.</param>
    /// <returns>A task that completes when the session is checked.</returns>
    public static async Task OnValidatePrincipal(CookieValidatePrincipalContext cookieValidatePrincipalContext)
    {
        var timeProvider = cookieValidatePrincipalContext.HttpContext.RequestServices.GetRequiredService<TimeProvider>();
        var signedIn = cookieValidatePrincipalContext.Properties.Items.TryGetValue(SignedInKey, out var value)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
                ? parsed
                : DateTimeOffset.MinValue;
        if (timeProvider.GetUtcNow() - signedIn > MaxAge)
        {
            cookieValidatePrincipalContext.RejectPrincipal();
            await cookieValidatePrincipalContext.HttpContext.SignOutAsync(cookieValidatePrincipalContext.Scheme.Name);
        }
    }
}
