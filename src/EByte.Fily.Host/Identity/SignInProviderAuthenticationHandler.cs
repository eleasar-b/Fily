using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Roles;
using Microsoft.AspNetCore.Authentication;

namespace EByte.Fily.Host.Identity;

/// <summary>
/// The host's challenge and sign-out scheme: hands both to the sign-in provider plug-in, and gives
/// it every request first so it can answer its callbacks. API requests get 401 instead of a redirect.
/// It looks the provider up on every call and never keeps it.
/// </summary>
internal sealed class SignInProviderAuthenticationHandler : IAuthenticationRequestHandler, IAuthenticationSignOutHandler
{
    /// <summary>The scheme's name.</summary>
    public const string SchemeName = "Fily.SignInProvider";

    private readonly FeatureRoleLookup _featureRoleLookup;
    private HttpContext? _httpContext;

    /// <summary>Creates the handler.</summary>
    /// <param name="featureRoleLookup">Finds the sign-in provider.</param>
    public SignInProviderAuthenticationHandler(FeatureRoleLookup featureRoleLookup)
    {
        _featureRoleLookup = featureRoleLookup;
    }

    private HttpContext HttpContext => _httpContext ?? throw new InvalidOperationException("The handler is not initialized.");

    /// <inheritdoc />
    public Task InitializeAsync(AuthenticationScheme scheme, HttpContext context)
    {
        _httpContext = context;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> HandleRequestAsync()
    {
        // Without a provider no request can be a sign-in callback; the probes must work without one.
        return _featureRoleLookup.Find<ISignInProvider>()?.HandleRequestAsync(HttpContext) ?? Task.FromResult(false);
    }

    /// <inheritdoc />
    public Task<AuthenticateResult> AuthenticateAsync()
    {
        // The session cookie authenticates; this scheme only starts and ends sessions.
        return Task.FromResult(AuthenticateResult.NoResult());
    }

    /// <inheritdoc />
    public Task ChallengeAsync(AuthenticationProperties? properties)
    {
        if (IsApiRequest(HttpContext.Request))
        {
            HttpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        properties ??= new AuthenticationProperties();
        properties.RedirectUri ??= HttpContext.Request.PathBase + HttpContext.Request.Path + HttpContext.Request.QueryString;
        return _featureRoleLookup.Require<ISignInProvider>().ChallengeAsync(HttpContext, properties);
    }

    /// <inheritdoc />
    public Task ForbidAsync(AuthenticationProperties? properties)
    {
        HttpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SignOutAsync(AuthenticationProperties? properties)
    {
        return _featureRoleLookup.Require<ISignInProvider>().SignOutAsync(HttpContext, properties ?? new AuthenticationProperties());
    }

    private static bool IsApiRequest(HttpRequest httpRequest)
    {
        return httpRequest.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
    }
}
