using System.Globalization;
using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Users;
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

    /// <summary>
    /// Notes the time of sign-in as the last check, which sign-in plug-in started the session, and a
    /// new session id (<see cref="FilyClaimTypes.SessionId"/>), and records the session: from now on
    /// it lasts only while its record does (<see cref="OnValidatePrincipal"/>).
    /// </summary>
    /// <param name="cookieSigningInContext">The sign-in.</param>
    /// <returns>A task that completes when the session is recorded.</returns>
    public static async Task OnSigningIn(CookieSigningInContext cookieSigningInContext)
    {
        cookieSigningInContext.Properties.Items[CheckedKey] = Now(cookieSigningInContext.HttpContext).ToString("O", CultureInfo.InvariantCulture);

        if (cookieSigningInContext.Principal?.Identity is ClaimsIdentity sessionIdentity)
        {
            Replace(sessionIdentity, FilyClaimTypes.SessionId, Guid.NewGuid().ToString());
        }

        // shortcut: the one sign-in provider started the session; with a sign-in picker the picked one does.
        var signInProvider = cookieSigningInContext.HttpContext.RequestServices.GetRequiredService<FeatureRoleLookup>().Find<ISignInProvider>();
        if (signInProvider is not null && cookieSigningInContext.Principal?.Identity is ClaimsIdentity claimsIdentity)
        {
            Replace(claimsIdentity, FilyClaimTypes.SignInPlugin, FeatureRoleLookup.PluginKeyOf(signInProvider));
        }

        if (cookieSigningInContext.Principal is { } principal && Guid.TryParse(principal.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId))
        {
            var httpContext = cookieSigningInContext.HttpContext;
            var userAccount = await httpContext.RequestServices.GetRequiredService<UserAccountResolver>().GetUserAccountAsync(principal, httpContext.RequestAborted);
            var now = Now(httpContext);
            await httpContext.RequestServices.GetRequiredService<IUserStore>().TouchSessionAsync(
                new UserSession(sessionId, userAccount.Id, now, now, UserAccountMiddleware.ClientOf(httpContext)),
                httpContext.RequestAborted);
        }
    }

    /// <summary>
    /// Ends a session whose record is gone, and asks the sign-in provider about a session whose last
    /// check is older than <see cref="Interval"/>, and ends it if the identity provider has ended it.
    /// </summary>
    /// <param name="cookieValidatePrincipalContext">The session to check.</param>
    /// <returns>A task that completes when the session is checked.</returns>
    public static async Task OnValidatePrincipal(CookieValidatePrincipalContext cookieValidatePrincipalContext)
    {
        var httpContext = cookieValidatePrincipalContext.HttpContext;

        // A session without a record has ended, such as one the person signed out from another browser.
        // Sessions from before the claim existed have no record; they end within the cookie's lifetime.
        // shortcut: one indexed query per request, so ending a session works at once on every pod; cache per pod if it shows in profiles.
        if (Guid.TryParse(cookieValidatePrincipalContext.Principal?.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId)
            && !await httpContext.RequestServices.GetRequiredService<IUserStore>().SessionExistsAsync(sessionId, httpContext.RequestAborted))
        {
            cookieValidatePrincipalContext.RejectPrincipal();
            await httpContext.SignOutAsync(cookieValidatePrincipalContext.Scheme.Name);
            return;
        }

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
        var signInProvider = httpContext.RequestServices.GetRequiredService<FeatureRoleLookup>().Find<ISignInProvider>();
        if (signInProvider is not null && !await signInProvider.RevalidateAsync(httpContext, cookieValidatePrincipalContext.Properties))
        {
            var endedPrincipal = cookieValidatePrincipalContext.Principal; // RejectPrincipal clears it.
            cookieValidatePrincipalContext.RejectPrincipal();
            await httpContext.SignOutAsync(cookieValidatePrincipalContext.Scheme.Name);
            await RemoveRecordAsync(httpContext, endedPrincipal);
            return;
        }

        cookieValidatePrincipalContext.Properties.Items[CheckedKey] = now.ToString("O", CultureInfo.InvariantCulture);
        cookieValidatePrincipalContext.ShouldRenew = true;
    }

    /// <summary>
    /// Removes the record (<see cref="UserSession"/>) of a session that ended. A failure is only
    /// logged: the session has ended anyway, and <see cref="SessionCleanup"/> removes the record later.
    /// </summary>
    /// <param name="httpContext">The request that ended the session.</param>
    /// <param name="claimsPrincipal">The session's principal; one without a session id has no record.</param>
    /// <returns>A task that completes when the record is removed.</returns>
    public static async Task RemoveRecordAsync(HttpContext httpContext, ClaimsPrincipal? claimsPrincipal)
    {
        if (!Guid.TryParse(claimsPrincipal?.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId))
        {
            return;
        }

        try
        {
            await httpContext.RequestServices.GetRequiredService<IUserStore>().RemoveSessionAsync(sessionId, httpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            SessionLog.RemoveFailed(httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SessionRevalidation)), ex);
        }
    }

    private static void Replace(ClaimsIdentity claimsIdentity, string claimType, string value)
    {
        // A sign-in plug-in may not set the host's claims.
        foreach (var claim in claimsIdentity.FindAll(claimType).ToList())
        {
            claimsIdentity.RemoveClaim(claim);
        }

        claimsIdentity.AddClaim(new Claim(claimType, value));
    }

    private static DateTimeOffset Now(HttpContext httpContext)
    {
        return httpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
    }
}
