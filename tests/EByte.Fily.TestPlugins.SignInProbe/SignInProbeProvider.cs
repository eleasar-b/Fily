using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace EByte.Fily.TestPlugins.SignInProbe;

/// <summary>Signs nobody in; it only counts as a sign-in plug-in.</summary>
internal sealed class SignInProbeProvider : ISignInProvider
{
    /// <inheritdoc />
    public Task ChallengeAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> HandleRequestAsync(HttpContext httpContext)
    {
        return Task.FromResult(false);
    }

    /// <inheritdoc />
    public Task SignOutAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RevalidateAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Uri? AccountPageUrl => null;
}
