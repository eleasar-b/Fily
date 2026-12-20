using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Roles;
using EByte.Fily.Host.Users;
using Microsoft.AspNetCore.Authentication;

namespace EByte.Fily.Host.Identity;

/// <summary>Maps the endpoints of the signed-in person's session.</summary>
internal static class IdentityEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps <c>GET /api/me</c>, the signed-in person, <c>DELETE /api/me/sessions/{id}</c>, which ends one of
    /// their sessions, the shell's heartbeat, and <c>POST /auth/sign-out</c>, which ends the
    /// session here and at the identity provider. Sign-out is a POST, so another site cannot sign
    /// people out with a link; the session cookie is SameSite=Lax and not sent with cross-site posts.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapIdentity(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/me", async (HttpContext httpContext, IMetadataStore metadataStore, IUserStore userStore, FeatureRoleLookup featureRoleLookup, QuotaPolicy quotaPolicy, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        {
            var userAccount = httpContext.GetUserAccount();
            var storageUsage = await metadataStore.GetStorageUsageAsync([userAccount.Id], timeProvider.GetUtcNow(), cancellationToken);
            var userSessions = await userStore.GetSessionsAsync(userAccount.Id, cancellationToken);
            // A session without the claim (signed in before sessions were recorded) marks none as current.
            var currentSessionId = Guid.TryParse(httpContext.User.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId) ? sessionId : Guid.Empty;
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
        });

        // Ends one of the person's sessions, such as a browser left signed in elsewhere: its next request is signed out.
        endpoints.MapDelete("/api/me/sessions/{sessionId:guid}", async (Guid sessionId, HttpContext httpContext, IUserStore userStore, CancellationToken cancellationToken) =>
        {
            var userSessions = await userStore.GetSessionsAsync(httpContext.GetUserAccount().Id, cancellationToken);
            if (!userSessions.Any(s => s.Id == sessionId))
            {
                return Results.NotFound();
            }

            await userStore.RemoveSessionAsync(sessionId, cancellationToken);
            return Results.NoContent();
        });

        // The shell calls it every few minutes, so the session check runs here and not in a request the person waits for.
        endpoints.MapGet(SessionRevalidation.HeartbeatPath, () =>
        {
            return Results.NoContent();
        });

        endpoints.MapPost("/auth/sign-out", async (HttpContext httpContext) =>
        {
            // The provider first, with the session's tokens: it may revoke them, and the cookie holds them.
            var authenticationProperties = new AuthenticationProperties { RedirectUri = "/" };
            var authenticateResult = await httpContext.AuthenticateAsync(ISignInProvider.SessionScheme);
            if (authenticateResult.Properties is not null)
            {
                authenticationProperties.StoreTokens(authenticateResult.Properties.GetTokens());
            }

            await httpContext.SignOutAsync(SignInProviderAuthenticationHandler.SchemeName, authenticationProperties);
            await httpContext.SignOutAsync(ISignInProvider.SessionScheme);
            // After the cookie, so signing out works while the database is down.
            await SessionRevalidation.RemoveRecordAsync(httpContext, authenticateResult.Principal);
        }).AllowAnonymous(); // A session that ended while the page was open must not send the browser through sign-in to a GET here.
    }
}
