using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// A sign-in provider that redirects to a made-up identity provider and answers <see cref="CallbackPath"/>
/// by signing in a test person to the host's session.
/// </summary>
internal sealed class FakeSignInProvider : ISignInProvider
{
    /// <summary>The made-up identity provider's sign-in page.</summary>
    public const string SignInUrl = "https://idp.example.com/sign-in";

    /// <summary>The made-up identity provider's sign-out page.</summary>
    public const string SignOutUrl = "https://idp.example.com/sign-out";

    /// <summary>The path the provider answers itself.</summary>
    public const string CallbackPath = "/signin-fake";

    /// <inheritdoc />
    public Task ChallengeAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        httpContext.Response.Redirect(SignInUrl + "?returnUrl=" + Uri.EscapeDataString(authenticationProperties.RedirectUri ?? ""));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<bool> HandleRequestAsync(HttpContext httpContext)
    {
        if (httpContext.Request.Path != CallbackPath)
        {
            return false;
        }

        var claimsIdentity = new ClaimsIdentity([new Claim("sub", "fake-subject"), new Claim("name", "Grace Hopper")], "Fake", "name", "role");
        var authenticationProperties = new AuthenticationProperties();
        authenticationProperties.StoreTokens([new AuthenticationToken { Name = "refresh_token", Value = RefreshToken }]);
        await httpContext.SignInAsync(IdentityDefaults.SessionScheme, new ClaimsPrincipal(claimsIdentity), authenticationProperties);
        await httpContext.Response.WriteAsync("callback");
        return true;
    }

    /// <summary>The refresh token the provider keeps in every session it starts.</summary>
    public const string RefreshToken = "fake-refresh-token";

    /// <summary>Gets the refresh token the host handed over at the last sign-out.</summary>
    public string? SignedOutRefreshToken { get; private set; }

    /// <summary>Gets or sets a value indicating whether the made-up identity provider still accepts sessions.</summary>
    public bool SessionsValid { get; set; } = true;

    /// <summary>Gets how often the host asked whether a session is still valid.</summary>
    public int Revalidations { get; private set; }

    /// <inheritdoc />
    public Task<bool> RevalidateAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        Revalidations++;
        return Task.FromResult(SessionsValid);
    }

    /// <inheritdoc />
    public Task SignOutAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        SignedOutRefreshToken = authenticationProperties.GetTokenValue("refresh_token");
        httpContext.Response.Redirect(SignOutUrl);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Uri? AccountPageUrl { get; set; }
}
