using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Roles;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace EByte.Fily.Host.Users;

/// <summary>
/// Finds the account of every signed-in request and puts it on the request (see
/// <see cref="UserAccountHttpContextExtensions.GetUserAccount"/>). The first request of a new person
/// creates the account; later ones bring its name, email, groups and admin flag in step with the
/// session's claims. Requests of disabled accounts get 403. It also records the session
/// (<see cref="UserSession"/>) and when it was last used, at most every <see cref="LastActivePrecision"/> per pod.
/// </summary>
internal sealed class UserAccountMiddleware
{
    /// <summary>How stale <see cref="UserSession.LastActive"/> may get: a pod updates it at most this often.</summary>
    public static readonly TimeSpan LastActivePrecision = TimeSpan.FromMinutes(5);

    private const int MaxClientLength = 512;

    private readonly RequestDelegate _next;
    private readonly IUserStore _userStore;
    private readonly FeatureRoleLookup _featureRoleLookup;
    private readonly TimeProvider _timeProvider;
    private readonly IMemoryCache _memoryCache;
    private readonly string _adminGroup;

    /// <summary>Creates the middleware.</summary>
    /// <param name="next">The rest of the pipeline.</param>
    /// <param name="userStore">The user store.</param>
    /// <param name="featureRoleLookup">Finds the sign-in provider.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    /// <param name="memoryCache">Remembers which sessions this pod has recorded lately, so most requests write nothing.</param>
    /// <param name="userSettings">The settings of accounts, for the admin group.</param>
    public UserAccountMiddleware(RequestDelegate next, IUserStore userStore, FeatureRoleLookup featureRoleLookup, TimeProvider timeProvider, IMemoryCache memoryCache, IOptions<UserSettings> userSettings)
    {
        _memoryCache = memoryCache;
        _next = next;
        _userStore = userStore;
        _featureRoleLookup = featureRoleLookup;
        _timeProvider = timeProvider;
        _adminGroup = userSettings.Value.AdminGroup is { Length: > 0 } adminGroup ? adminGroup : UserSettings.DefaultAdminGroup;
    }

    /// <summary>Handles a request.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>A task that completes when the request is handled.</returns>
    public async Task InvokeAsync(HttpContext httpContext)
    {
        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            // shortcut: one indexed query per request; cache per pod for a few seconds if it shows in profiles.
            var userAccount = await GetUserAccountAsync(httpContext.User, httpContext.RequestAborted);
            if (userAccount.IsDisabled)
            {
                httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
                await httpContext.Response.WriteAsync("Your Fily account is disabled. Ask an administrator to enable it.");
                return;
            }

            await TouchSessionAsync(httpContext, userAccount, httpContext.RequestAborted);
            httpContext.Features.Set(userAccount);
        }

        await _next(httpContext);
    }

    private async Task<UserAccount> GetUserAccountAsync(ClaimsPrincipal claimsPrincipal, CancellationToken cancellationToken)
    {
        var externalId = claimsPrincipal.FindFirstValue(FilyClaimTypes.ExternalId)
            ?? throw new InvalidOperationException($"The session has no '{FilyClaimTypes.ExternalId}' claim.");

        // Sessions from before the claim existed came from the one sign-in provider there is.
        var signInPluginKey = claimsPrincipal.FindFirstValue(FilyClaimTypes.SignInPlugin)
            ?? (_featureRoleLookup.Find<ISignInProvider>() is { } signInProvider ? FeatureRoleLookup.PluginKeyOf(signInProvider) : null)
            ?? throw new InvalidOperationException($"The session has no '{FilyClaimTypes.SignInPlugin}' claim.");
        var name = claimsPrincipal.FindFirstValue(FilyClaimTypes.Name) ?? claimsPrincipal.Identity?.Name ?? externalId;
        var email = claimsPrincipal.FindFirstValue(FilyClaimTypes.Email);
        string[] groups = [.. claimsPrincipal.FindAll(FilyClaimTypes.Groups).Select(c => c.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var isAdmin = groups.Contains(_adminGroup, StringComparer.Ordinal);

        var now = _timeProvider.GetUtcNow();
        var candidate = new UserAccount(Guid.NewGuid(), signInPluginKey, externalId, name, email, groups, isAdmin, false, Quota.Default, now, now);
        var userAccount = await _userStore.GetOrAddUserAsync(candidate, cancellationToken);
        if (userAccount.Name != name || userAccount.Email != email || userAccount.IsAdmin != isAdmin || !userAccount.Groups.SequenceEqual(groups))
        {
            userAccount = userAccount with { Name = name, Email = email, Groups = groups, IsAdmin = isAdmin };
            await _userStore.UpdateProfileAsync(userAccount, cancellationToken);
        }

        return userAccount;
    }

    private async Task TouchSessionAsync(HttpContext httpContext, UserAccount userAccount, CancellationToken cancellationToken)
    {
        // Sessions from before the claim existed are not recorded; they end within the cookie's lifetime.
        var now = _timeProvider.GetUtcNow();
        if (!Guid.TryParse(httpContext.User.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId)
            || (_memoryCache.TryGetValue(sessionId, out DateTimeOffset touched) && now - touched < LastActivePrecision))
        {
            return;
        }

        // Pods race harmlessly here: each writes a time within the precision.
        var client = httpContext.Request.Headers[HeaderNames.UserAgent].ToString() is { Length: > 0 } userAgent ? userAgent[..Math.Min(userAgent.Length, MaxClientLength)] : null;
        await _userStore.TouchSessionAsync(new UserSession(sessionId, userAccount.Id, now, now, client), cancellationToken);
        // The entry's own expiry only bounds the cache; the comparison above goes by TimeProvider.
        _memoryCache.Set(sessionId, now, LastActivePrecision);
    }
}
