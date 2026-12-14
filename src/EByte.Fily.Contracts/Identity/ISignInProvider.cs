using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// Signs people in with an identity provider, such as an OpenID Connect server. The host owns the
/// session: it keeps it in a cookie of the scheme <see cref="IdentityDefaults.SessionScheme"/>, sends
/// people who are not signed in here, and asks here to sign them out. A provider signs a person in
/// by calling <c>HttpContext.SignInAsync(IdentityDefaults.SessionScheme, principal)</c>.
/// </summary>
public interface ISignInProvider
{
    /// <summary>Starts a sign-in, usually by redirecting the browser to the identity provider.</summary>
    /// <param name="httpContext">The request of a person who is not signed in.</param>
    /// <param name="authenticationProperties">Where to return afterwards (<see cref="AuthenticationProperties.RedirectUri"/>).</param>
    /// <returns>A task that completes when the response is written.</returns>
    Task ChallengeAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties);

    /// <summary>
    /// Handles the provider's own requests, such as the callback from the identity provider. The host
    /// calls it for every request before anything else runs.
    /// </summary>
    /// <param name="httpContext">The request.</param>
    /// <returns><see langword="true"/> if the provider has answered the request and nothing else may run.</returns>
    Task<bool> HandleRequestAsync(HttpContext httpContext);

    /// <summary>
    /// Signs the person out at the identity provider, usually with a redirect to it. The host removes
    /// its session cookie afterwards.
    /// </summary>
    /// <param name="httpContext">The request of a signed-in person.</param>
    /// <param name="authenticationProperties">Where to return afterwards (<see cref="AuthenticationProperties.RedirectUri"/>).</param>
    /// <returns>A task that completes when the response is written.</returns>
    Task SignOutAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties);
}
