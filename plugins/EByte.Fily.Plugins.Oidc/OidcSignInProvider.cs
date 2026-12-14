using System.Text.Encodings.Web;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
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
    public async Task<bool> RevalidateAsync(HttpContext httpContext, AuthenticationProperties authenticationProperties)
    {
        var refreshToken = authenticationProperties.GetTokenValue("refresh_token");
        if (refreshToken is null)
        {
            // shortcut: an identity provider that issues no refresh token cannot be asked; such sessions end only when idle.
            return true;
        }

        var logger = _loggerFactory.CreateLogger<OidcSignInProvider>();
        var openIdConnectOptions = _optionsMonitor.Get(SchemeName);
        var cancellationToken = httpContext.RequestAborted;
        try
        {
            var openIdConnectConfiguration = await openIdConnectOptions.ConfigurationManager!.GetConfigurationAsync(cancellationToken);
            using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, openIdConnectConfiguration.TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = refreshToken,
                    ["client_id"] = openIdConnectOptions.ClientId!,
                    ["client_secret"] = openIdConnectOptions.ClientSecret ?? "",
                }),
            };
            using var httpResponseMessage = await openIdConnectOptions.Backchannel.SendAsync(httpRequestMessage, cancellationToken);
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
        var openIdConnectHandler = await CreateHandlerAsync(httpContext);
        await openIdConnectHandler.SignOutAsync(authenticationProperties);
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
