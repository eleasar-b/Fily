using System.Security.Claims;
using System.Text.Encodings.Web;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// Signs every request in as a test user. A request with the header <see cref="AnonymousHeader"/> gets
/// only what the real session cookie says, so a test can sign in through the sign-in provider.
/// </summary>
internal sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>The scheme's name.</summary>
    public const string SchemeName = "Test";

    /// <summary>A request header that leaves the request to the session cookie.</summary>
    public const string AnonymousHeader = "X-Test-Anonymous";

    /// <summary>The test user's subject.</summary>
    public const string Subject = "test-subject";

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
            return Context.AuthenticateAsync(IdentityDefaults.SessionScheme);
        }

        var claimsIdentity = new ClaimsIdentity([new Claim("sub", Subject), new Claim("name", "Ada Lovelace"), new Claim("email", "ada@example.com")], SchemeName, "name", "role");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(claimsIdentity), SchemeName)));
    }
}
