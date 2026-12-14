using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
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
        endpoints.MapGet("/api/me", (ClaimsPrincipal claimsPrincipal) =>
        {
            var subject = claimsPrincipal.FindFirstValue("sub") ?? claimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var name = claimsPrincipal.FindFirstValue("name") ?? claimsPrincipal.FindFirstValue("preferred_username") ?? claimsPrincipal.Identity?.Name ?? subject;
            return new CurrentUser(subject, name, claimsPrincipal.FindFirstValue("email"));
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
            var authenticateResult = await httpContext.AuthenticateAsync(IdentityDefaults.SessionScheme);
            if (authenticateResult.Properties is not null)
            {
                authenticationProperties.StoreTokens(authenticateResult.Properties.GetTokens());
            }

            await httpContext.SignOutAsync(SignInProviderAuthenticationHandler.SchemeName, authenticationProperties);
            await httpContext.SignOutAsync(IdentityDefaults.SessionScheme);
        }).AllowAnonymous(); // A session that ended while the page was open must not send the browser through sign-in to a GET here.
    }
}
