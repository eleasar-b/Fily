using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;

namespace EByte.Fily.Host.Identity;

/// <summary>Maps the endpoints of the signed-in person's session.</summary>
internal static class IdentityEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps <c>GET /api/me</c>, the signed-in person, and <c>POST /auth/sign-out</c>, which ends the
    /// session here and at the identity provider. Sign-out is a POST, so another site cannot sign
    /// people out with a link; the session cookie is SameSite=Lax and not sent with cross-site posts.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapIdentity(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/me", (HttpContext httpContext) =>
        {
            var userAccount = httpContext.GetUserAccount();
            return new CurrentUser(userAccount.Id, userAccount.Subject, userAccount.Name, userAccount.Email, userAccount.IsAdmin);
        });

        endpoints.MapPost("/auth/sign-out", async (HttpContext httpContext) =>
        {
            // The provider first: it may need the session's tokens, which the cookie holds.
            await httpContext.SignOutAsync(SignInProviderAuthenticationHandler.SchemeName, new AuthenticationProperties { RedirectUri = "/" });
            await httpContext.SignOutAsync(IdentityDefaults.SessionScheme);
        }).AllowAnonymous(); // A session that ended while the page was open must not send the browser through sign-in to a GET here.
    }
}
