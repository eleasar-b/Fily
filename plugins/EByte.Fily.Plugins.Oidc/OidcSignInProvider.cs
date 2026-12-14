using System.Text.Encodings.Web;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Plugins.Oidc;

/// <summary>
/// Runs ASP.NET Core's OpenID Connect handler for the host: a new handler per request, as the
/// authentication middleware would create it. The handler signs in to the host's session scheme.
/// </summary>
internal sealed class OidcSignInProvider : ISignInProvider
{
    /// <summary>The handler's scheme name; it appears only in the plug-in's options and logs.</summary>
    public const string SchemeName = "Fily.Oidc";

    private static readonly AuthenticationScheme _scheme = new(SchemeName, "OpenID Connect", typeof(OpenIdConnectHandler));

    private readonly IOptionsMonitor<OpenIdConnectOptions> _optionsMonitor;
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>Creates the provider.</summary>
    /// <param name="optionsMonitor">The handler's options.</param>
    /// <param name="loggerFactory">The host's logger factory.</param>
    public OidcSignInProvider(IOptionsMonitor<OpenIdConnectOptions> optionsMonitor, ILoggerFactory loggerFactory)
    {
        _optionsMonitor = optionsMonitor;
        _loggerFactory = loggerFactory;
    }

    /// <inheritdoc />
    public async Task ChallengeAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        var openIdConnectHandler = await CreateHandlerAsync(httpContext);
        await openIdConnectHandler.ChallengeAsync(authenticationProperties);
    }

    /// <inheritdoc />
    public async Task<bool> HandleRequestAsync(HttpContext httpContext)
    {
        var openIdConnectHandler = await CreateHandlerAsync(httpContext);
        return await openIdConnectHandler.HandleRequestAsync();
    }

    /// <inheritdoc />
    public async Task SignOutAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        var openIdConnectHandler = await CreateHandlerAsync(httpContext);
        await openIdConnectHandler.SignOutAsync(authenticationProperties);
    }

    private async Task<OpenIdConnectHandler> CreateHandlerAsync(HttpContext httpContext)
    {
        var openIdConnectHandler = new OpenIdConnectHandler(_optionsMonitor, _loggerFactory, HtmlEncoder.Default, UrlEncoder.Default);
        await openIdConnectHandler.InitializeAsync(_scheme, httpContext);
        return openIdConnectHandler;
    }
}
