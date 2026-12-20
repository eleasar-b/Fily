using System.Text.Encodings.Web;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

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
    private readonly IConfiguration _configuration;

    /// <summary>Creates the provider.</summary>
    /// <param name="optionsMonitor">The handler's options.</param>
    /// <param name="loggerFactory">The host's logger factory.</param>
    /// <param name="configuration">The application's configuration, read for settings that may change at run time.</param>
    public OidcSignInProvider(IOptionsMonitor<OpenIdConnectOptions> optionsMonitor, ILoggerFactory loggerFactory, IConfiguration configuration)
    {
        _optionsMonitor = optionsMonitor;
        _configuration = configuration;
        _loggerFactory = loggerFactory;
    }

    /// <inheritdoc />
    public Uri? AccountPageUrl
    {
        get
        {
            var value = _configuration[$"{OidcOptions.Section}:{nameof(OidcOptions.AccountPageUrl)}"];
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) ? uri : null;
        }
    }

    /// <inheritdoc />
    public async Task ChallengeAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        var openIdConnectHandler = await CreateHandlerAsync(httpContext);
        await openIdConnectHandler.ChallengeAsync(authenticationProperties);
    }

    /// <inheritdoc />
    public async Task<bool> RevalidateAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        var refreshToken = authenticationProperties.GetTokenValue("refresh_token");
        if (refreshToken is null)
        {
            // shortcut: an identity provider that issues no refresh token cannot be asked; such sessions end only when idle.
            return true;
        }

        var logger = _loggerFactory.CreateLogger<OidcSignInProvider>();
        var cancellationToken = httpContext.RequestAborted;
        try
        {
            var openIdConnectConfiguration = await _optionsMonitor.Get(SchemeName).ConfigurationManager!.GetConfigurationAsync(cancellationToken);
            using var httpResponseMessage = await PostAsync(openIdConnectConfiguration.TokenEndpoint, ("grant_type", "refresh_token"), ("refresh_token", refreshToken), cancellationToken);
            var openIdConnectMessage = new OpenIdConnectMessage(await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken));
            if (httpResponseMessage.IsSuccessStatusCode)
            {
                StoreNewTokens(authenticationProperties, openIdConnectMessage);
                return true;
            }

            // invalid_grant: the session ended at the identity provider, or the person was disabled.
            if (openIdConnectMessage.Error == "invalid_grant")
            {
                OidcLog.SessionEnded(logger, openIdConnectMessage.ErrorDescription);
                return false;
            }

            OidcLog.RevalidationFailed(logger, $"{(int)httpResponseMessage.StatusCode} {openIdConnectMessage.Error}");
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or ArgumentException or OperationCanceledException)
        {
            // An unreachable identity provider, or one that answers nonsense, must not sign everybody out.
            OidcLog.RevalidationFailed(logger, ex.GetType().Name);
            return true;
        }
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
        await RevokeRefreshTokenAsync(authenticationProperties.GetTokenValue("refresh_token"), httpContext.RequestAborted);
        var openIdConnectHandler = await CreateHandlerAsync(httpContext);
        await openIdConnectHandler.SignOutAsync(authenticationProperties);
    }

    /// <summary>
    /// Ends the offline session of a refresh token at the identity provider (RFC 7009). Signing out
    /// ends the browser session there, but not the offline session that offline_access started.
    /// </summary>
    private async Task RevokeRefreshTokenAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (refreshToken is null)
        {
            return;
        }

        try
        {
            var openIdConnectConfiguration = await _optionsMonitor.Get(SchemeName).ConfigurationManager!.GetConfigurationAsync(cancellationToken);
            if (!string.IsNullOrEmpty(openIdConnectConfiguration.RevocationEndpoint))
            {
                using var httpResponseMessage = await PostAsync(openIdConnectConfiguration.RevocationEndpoint, ("token", refreshToken), ("token_type_hint", "refresh_token"), cancellationToken);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or ArgumentException or OperationCanceledException)
        {
            // Sign-out goes on: the cookie with the token is deleted, and the offline session expires when idle.
            OidcLog.RevocationFailed(_loggerFactory.CreateLogger<OidcSignInProvider>(), ex.GetType().Name);
        }
    }

    /// <summary>Posts a form to an endpoint of the identity provider, authenticated with the client id and secret.</summary>
    private Task<HttpResponseMessage> PostAsync(string? endpoint, (string Name, string Value) first, (string Name, string Value) second, CancellationToken cancellationToken)
    {
        var openIdConnectOptions = _optionsMonitor.Get(SchemeName);
        var httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                [first.Name] = first.Value,
                [second.Name] = second.Value,
                ["client_id"] = openIdConnectOptions.ClientId!,
                ["client_secret"] = openIdConnectOptions.ClientSecret ?? "",
            }),
        };
        return openIdConnectOptions.Backchannel.SendAsync(httpRequestMessage, cancellationToken);
    }

    private static void StoreNewTokens(AuthenticationProperties authenticationProperties, OpenIdConnectMessage openIdConnectMessage)
    {
        var tokens = authenticationProperties.GetTokens().ToDictionary(t => t.Name, t => t.Value);
        if (!string.IsNullOrEmpty(openIdConnectMessage.RefreshToken))
        {
            tokens["refresh_token"] = openIdConnectMessage.RefreshToken;
        }

        if (!string.IsNullOrEmpty(openIdConnectMessage.IdToken))
        {
            tokens["id_token"] = openIdConnectMessage.IdToken;
        }

        authenticationProperties.StoreTokens(tokens.Select(t => new AuthenticationToken { Name = t.Key, Value = t.Value }).ToList());
    }

    private async Task<OpenIdConnectHandler> CreateHandlerAsync(HttpContext httpContext)
    {
        var openIdConnectHandler = new OpenIdConnectHandler(_optionsMonitor, _loggerFactory, HtmlEncoder.Default, UrlEncoder.Default);
        await openIdConnectHandler.InitializeAsync(_scheme, httpContext);
        return openIdConnectHandler;
    }
}
