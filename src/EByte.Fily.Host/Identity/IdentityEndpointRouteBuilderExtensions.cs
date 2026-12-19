using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Hosting;
using Microsoft.AspNetCore.Authentication;

namespace EByte.Fily.Host.Identity;

/// <summary>Maps the endpoints of the signed-in person's session.</summary>
internal static class IdentityEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps <c>GET /api/me</c>, the signed-in person, the shell's heartbeat, and <c>POST /auth/sign-out</c>, which ends the
    /// session here and at the identity provider. Sign-out is a POST, so another site cannot sign
    /// people out with a link; the session cookie is SameSite=Lax and not sent with cross-site posts.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapIdentity(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/me", (HttpContext httpContext) =>
        {
            var userAccount = httpContext.GetUserAccount();
            return new CurrentUser(userAccount.Id, userAccount.Name, userAccount.Email, userAccount.IsAdmin);
        });

        // The shell calls it every few minutes, so the session check runs here and not in a request the person waits for.
        endpoints.MapGet(SessionRevalidation.HeartbeatPath, () =>
        {
            return Results.NoContent();
        });

        endpoints.MapPost("/auth/sign-out", async (HttpContext httpContext, FilyStores filyStores) =>
        {
            // The provider first, with the session's tokens: it may revoke them, and the cookie holds them.
            var authenticationProperties = new AuthenticationProperties { RedirectUri = "/" };
            var authenticateResult = await httpContext.AuthenticateAsync(ISignInProvider.SessionScheme);
            if (authenticateResult.Properties is not null)
            {
                authenticationProperties.StoreTokens(authenticateResult.Properties.GetTokens());
            }

            if (Guid.TryParse(authenticateResult.Principal?.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId))
            {
                await filyStores.Users.RemoveSessionAsync(sessionId, httpContext.RequestAborted);
            }

            await httpContext.SignOutAsync(SignInProviderAuthenticationHandler.SchemeName, authenticationProperties);
            await httpContext.SignOutAsync(ISignInProvider.SessionScheme);
        }).AllowAnonymous(); // A session that ended while the page was open must not send the browser through sign-in to a GET here.
    }
}
