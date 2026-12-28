using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Identity;

/// <summary>The signed-in person's session: who they are, ending one of their sessions, the shell's heartbeat, and sign-out.</summary>
/// <param name="userStore">The accounts and their sessions.</param>
/// <param name="metadataStore">The file tree, for the storage the person uses.</param>
/// <param name="featureRoleLookup">Finds the sign-in provider, for its account page.</param>
/// <param name="quotaPolicy">The effective quota.</param>
/// <param name="timeProvider">The clock, for which unfinished uploads still count.</param>
[ApiController]
// One section for the host in the API documentation, next to one per plug-in controller.
[Tags("Fily")]
internal sealed class IdentityController(IUserStore userStore, IMetadataStore metadataStore, FeatureRoleLookup featureRoleLookup, QuotaPolicy quotaPolicy, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>Returns the signed-in person with what the My account page shows.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The signed-in person.</returns>
    [HttpGet("/api/me")]
    public async Task<CurrentUser> GetCurrentUser(CancellationToken cancellationToken)
    {
        var userAccount = HttpContext.GetUserAccount();
        var storageUsage = await metadataStore.GetStorageUsageAsync([userAccount.Id], timeProvider.GetUtcNow(), cancellationToken);
        var userSessions = await userStore.GetSessionsAsync(userAccount.Id, cancellationToken);
        // A session without the claim (signed in before sessions were recorded) marks none as current.
        var currentSessionId = Guid.TryParse(User.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId) ? sessionId : Guid.Empty;
        return new CurrentUser(
            userAccount.Id,
            userAccount.Name,
            userAccount.Email,
            userAccount.IsAdmin,
            userAccount.Groups,
            userAccount.Created,
            quotaPolicy.GetQuotaBytes(userAccount),
            storageUsage.GetValueOrDefault(userAccount.Id) ?? new StorageUsage(0, 0, 0),
            [.. userSessions
                .OrderByDescending(s => s.Id == currentSessionId)
                .ThenByDescending(s => s.LastActive)
                .Select(s => new CurrentUserSession(s.Id, s.Created, s.LastActive, s.Client, s.Id == currentSessionId))],
            featureRoleLookup.Find<ISignInProvider>()?.AccountPageUrl);
    }

    /// <summary>Ends one of the person's sessions, such as a browser left signed in elsewhere: its next request is signed out.</summary>
    /// <param name="sessionId">The session to end.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>No content, or not found when the session is not one of the person's.</returns>
    [HttpDelete("/api/me/sessions/{sessionId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public async Task<IActionResult> EndOtherSession(Guid sessionId, CancellationToken cancellationToken)
    {
        var userSessions = await userStore.GetSessionsAsync(HttpContext.GetUserAccount().Id, cancellationToken);
        if (!userSessions.Any(s => s.Id == sessionId))
        {
            return NotFound();
        }

        await userStore.RemoveSessionAsync(sessionId, cancellationToken);
        return NoContent();
    }

    /// <summary>Does nothing; the shell calls it every few minutes, so the session check runs here and not in a request the person waits for.</summary>
    /// <returns>No content.</returns>
    [HttpGet(SessionRevalidation.HeartbeatPath)]
    public NoContentResult Heartbeat()
    {
        return NoContent();
    }

    /// <summary>
    /// Ends the session here and at the identity provider. Sign-out is a POST, so another site cannot sign
    /// people out with a link; the session cookie is SameSite=Lax and not sent with cross-site posts.
    /// Anonymous, so a session that ended while the page was open does not send the browser through sign-in to a GET here.
    /// </summary>
    /// <returns>A task that completes when the person is signed out.</returns>
    [HttpPost("/auth/sign-out")]
    [AllowAnonymous]
    public async Task EndSession()
    {
        // The provider first, with the session's tokens: it may revoke them, and the cookie holds them.
        var authenticationProperties = new AuthenticationProperties { RedirectUri = "/" };
        var authenticateResult = await HttpContext.AuthenticateAsync(ISignInProvider.SessionScheme);
        if (authenticateResult.Properties is not null)
        {
            authenticationProperties.StoreTokens(authenticateResult.Properties.GetTokens());
        }

        await HttpContext.SignOutAsync(SignInProviderAuthenticationHandler.SchemeName, authenticationProperties);
        await HttpContext.SignOutAsync(ISignInProvider.SessionScheme);
        // After the cookie, so signing out works while the database is down.
        await SessionRevalidation.RemoveRecordAsync(HttpContext, authenticateResult.Principal);
    }
}
