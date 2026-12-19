using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Hosting;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Host.Users;

/// <summary>
/// Finds the account of every signed-in request and puts it on the request (see
/// <see cref="UserAccountHttpContextExtensions.GetUserAccount"/>). The first request of a new person
/// creates the account; later ones bring its name, email, groups and admin flag in step with the
/// session's claims. Requests of disabled accounts get 403.
/// </summary>
internal sealed class UserAccountMiddleware
{
    private readonly RequestDelegate _next;
    private readonly FilyStores _filyStores;
    private readonly TimeProvider _timeProvider;
    private readonly string _adminGroup;

    /// <summary>Creates the middleware.</summary>
    /// <param name="next">The rest of the pipeline.</param>
    /// <param name="filyStores">Finds the user store.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    /// <param name="userSettings">The settings of accounts, for the admin group.</param>
    public UserAccountMiddleware(RequestDelegate next, FilyStores filyStores, TimeProvider timeProvider, IOptions<UserSettings> userSettings)
    {
        _next = next;
        _filyStores = filyStores;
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

            httpContext.Features.Set(userAccount);
        }

        await _next(httpContext);
    }

    private async Task<UserAccount> GetUserAccountAsync(ClaimsPrincipal claimsPrincipal, CancellationToken cancellationToken)
    {
        var externalId = claimsPrincipal.FindFirstValue(IdentityDefaults.ExternalIdClaim)
            ?? throw new InvalidOperationException($"The session has no '{IdentityDefaults.ExternalIdClaim}' claim.");

        // Sessions from before the claim existed came from the one sign-in provider there is.
        var signInPluginKey = claimsPrincipal.FindFirstValue(IdentityDefaults.SignInPluginClaim)
            ?? (_filyStores.FindSignInProvider() is { } signInProvider ? FilyStores.SignInPluginKeyOf(signInProvider) : null)
            ?? throw new InvalidOperationException($"The session has no '{IdentityDefaults.SignInPluginClaim}' claim.");
        var name = claimsPrincipal.FindFirstValue(IdentityDefaults.NameClaim) ?? claimsPrincipal.Identity?.Name ?? externalId;
        var email = claimsPrincipal.FindFirstValue(IdentityDefaults.EmailClaim);
        string[] groups = [.. claimsPrincipal.FindAll(IdentityDefaults.GroupsClaim).Select(c => c.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var isAdmin = groups.Contains(_adminGroup, StringComparer.Ordinal);

        var userStore = _filyStores.Users;
        var now = _timeProvider.GetUtcNow();
        var candidate = new UserAccount(Guid.NewGuid(), signInPluginKey, externalId, name, email, groups, isAdmin, false, null, now, now);
        var userAccount = await userStore.GetOrAddUserAsync(candidate, cancellationToken);
        if (userAccount.Name != name || userAccount.Email != email || userAccount.IsAdmin != isAdmin || !userAccount.Groups.SequenceEqual(groups))
        {
            userAccount = userAccount with { Name = name, Email = email, Groups = groups, IsAdmin = isAdmin };
            await userStore.UpdateProfileAsync(userAccount, cancellationToken);
        }

        // Pods race harmlessly here: each writes a time within the precision.
        if (now - userAccount.LastActive >= IdentityDefaults.LastActivePrecision)
        {
            userAccount = userAccount with { LastActive = now };
            await userStore.SetLastActiveAsync(userAccount.Id, now, cancellationToken);
        }

        return userAccount;
    }
}
