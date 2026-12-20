using EByte.Fily.Contracts.Roles;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// Signs people in with an identity provider, such as an OpenID Connect server. The host owns the
/// session: it keeps it in a cookie of the scheme <see cref="SessionScheme"/>, sends
/// people who are not signed in here, and asks here to sign them out. A provider signs a person in
/// by calling <c>HttpContext.SignInAsync(SessionScheme, principal)</c>.
/// </summary>
[FilyRole("Fily.SignIn", "Sign-in", RoleCardinality.AtLeastOne, Description = "Signs people in.")]
public interface ISignInProvider
{
    /// <summary>The authentication scheme of the host's session cookie, which sign-in providers sign in to.</summary>
    const string SessionScheme = "Fily.Session";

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

    /// <summary>
    /// Asks the identity provider whether a session is still valid, such as with its refresh token.
    /// The host calls it every few minutes while the session is used. The provider may update the
    /// tokens in <paramref name="authenticationProperties"/>; the host then renews the cookie.
    /// </summary>
    /// <param name="httpContext">The request that uses the session.</param>
    /// <param name="authenticationProperties">The session's properties, with the tokens the provider stored at sign-in.</param>
    /// <returns>
    /// <see langword="false"/> only if the identity provider has ended or refused the session;
    /// <see langword="true"/> if it is valid or the provider cannot tell, such as when it is unreachable.
    /// </returns>
    Task<bool> RevalidateAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties);

    /// <summary>
    /// Gets the page where people change their name, email or password at the identity provider,
    /// or <see langword="null"/> if there is none or it is not configured. My account links to it.
    /// </summary>
    Uri? AccountPageUrl { get; }
}
