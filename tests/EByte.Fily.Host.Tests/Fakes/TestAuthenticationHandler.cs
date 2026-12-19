using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// Signs every request in as a test user: Ada Lovelace (<see cref="Subject"/>), or the subject in
/// <see cref="UserHeader"/> with the groups in <see cref="GroupsHeader"/>. A request with the header
/// <see cref="AnonymousHeader"/> gets only what the real session cookie says, so a test can sign in
/// through the sign-in provider.
/// </summary>
internal sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>The scheme's name.</summary>
    public const string SchemeName = "Test";

    /// <summary>A request header that leaves the request to the session cookie.</summary>
    public const string AnonymousHeader = "X-Test-Anonymous";

    /// <summary>A request header with the subject of another test user, who is also their name.</summary>
    public const string UserHeader = "X-Test-User";

    /// <summary>A request header with the test user's groups, separated by commas.</summary>
    public const string GroupsHeader = "X-Test-Groups";

    /// <summary>The test user's subject.</summary>
    public const string Subject = "test-subject";

    /// <summary>The sign-in plug-in key that the test sessions carry.</summary>
    public const string SignInPluginKey = "Fily.Test";

    /// <summary>Creates the handler.</summary>
    /// <param name="optionsMonitor">The scheme's options.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <param name="urlEncoder">The URL encoder.</param>
    public TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> optionsMonitor, ILoggerFactory loggerFactory, UrlEncoder urlEncoder)
        : base(optionsMonitor, loggerFactory, urlEncoder)
    {
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Headers.ContainsKey(AnonymousHeader))
        {
            return Context.AuthenticateAsync(ISignInProvider.SessionScheme);
        }

        var subject = Request.Headers[UserHeader].FirstOrDefault();
        List<Claim> claims = subject is null
            ? [new Claim("sub", Subject), new Claim("name", "Ada Lovelace"), new Claim("email", "ada@example.com")]
            : [new Claim("sub", subject), new Claim("name", subject)];
        claims.Add(new Claim(FilyClaimTypes.SignInPlugin, SignInPluginKey));
        claims.Add(new Claim(FilyClaimTypes.SessionId, SessionIdOf(subject ?? Subject).ToString()));
        foreach (var group in Request.Headers[GroupsHeader].FirstOrDefault()?.Split(',') ?? [])
        {
            claims.Add(new Claim("groups", group));
        }

        var claimsIdentity = new ClaimsIdentity(claims, SchemeName, "name", "role");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(claimsIdentity), SchemeName)));
    }

    /// <summary>Returns the id of the one session each test user has.</summary>
    /// <param name="subject">The user's id at the sign-in plug-in.</param>
    /// <returns>The session's id.</returns>
    public static Guid SessionIdOf(string subject)
    {
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(subject))[..16]);
    }
}
